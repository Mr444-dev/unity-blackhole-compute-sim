using UnityEngine;
using OmniTwin.BlackholeSimulation.Core;
using OmniTwin.BlackholeSimulation.Systems;
using OmniTwin.BlackholeSimulation.Rendering;

namespace OmniTwin.BlackholeSimulation.UI
{
    /// <summary>đź“ź Displays simulation backend, visibility, and CPU/GPU timing telemetry during play.</summary>
    [DisallowMultipleComponent]
    public sealed class BlackholeTelemetryHud : MonoBehaviour
    {
        [SerializeField] private BlackholeSimulationController simulation;
        [SerializeField] private BlackholeTidalDisruptionController tidalDisruption;

        private GUIStyle _panelStyle;
        private GUIStyle _textStyle;
        private GUIStyle _buttonStyle;
        private Texture2D _panelTexture;

        /// <summary>đź”— Allows the Editor scene builder to assign the simulation explicitly.</summary>
        public void SetSimulation(BlackholeSimulationController target) => simulation = target;
        public void SetTidalDisruptionController(BlackholeTidalDisruptionController target) => tidalDisruption = target;

        private readonly FrameTiming[] timing = new FrameTiming[1];
        private double gpu, displayGpu;
        private ulong lastFrame;
        private bool lens = true, doppler = true, orbit, recording;
        private float angle;
        private BlackholeCameraOrbitController controls;

        private void Update()
        {
            FrameTimingManager.CaptureFrameTimings();
            gpu = 0;
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0 &&
                timing[0].frameStartTimestamp != lastFrame)
            {
                lastFrame = timing[0].frameStartTimestamp;
                gpu = timing[0].gpuFrameTime;
                displayGpu = gpu;
            }
        }

        private void LateUpdate()
        {
            if (!orbit || simulation == null) return;
            angle += Time.unscaledDeltaTime * 0.13f;
            var target = simulation.transform.position;
            Camera cam = Camera.main;
            if (cam == null) return;
            cam.transform.position = target + new Vector3(16f * Mathf.Sin(angle), 2.3f + 3.8f * Mathf.Sin(angle * 2.5f), -16f * Mathf.Cos(angle));
            cam.transform.LookAt(target);
        }

        private void SetOrbit(bool enabled)
        {
            orbit = enabled;
            if (controls == null && Camera.main != null) controls = Camera.main.GetComponent<BlackholeCameraOrbitController>();
            if (controls != null) controls.enabled = !enabled;
        }

        private void OnDisable()
        {
            if (orbit) SetOrbit(false);
            Shader.SetGlobalFloat("_LensOff", 0);
            Shader.SetGlobalFloat("_DopplerOff", 0);
        }

        private void OnGUI()
        {
            if (recording || simulation == null || !simulation.isActiveAndEnabled) return;
            EnsureStyles();
            GUI.Box(new Rect(14,14,310,172), GUIContent.none, _panelStyle);
            GUI.Label(new Rect(26,20,288,20), $"ORBIT LAB    /    {simulation.ParticleCount:N0}    {simulation.Backend}", _textStyle);
            string ms = displayGpu > 0 ? $"{displayGpu:F2} ms" : "pending";
            string cpu = simulation.Backend == SimulationBackend.GPUCompute
                ? $"Submit {simulation.LastGpuCommandMilliseconds:F2} ms"
                : $"CPU step {simulation.LastTotalCpuStepMilliseconds:F2} ms";
            GUI.Label(new Rect(26,40,288,20), $"GPU frame  {ms}     {cpu}", _textStyle);
            if (GUI.Button(new Rect(25,65,136,24), lens ? "Lens   ON" : "Lens   OFF", _buttonStyle))
            {
                lens = !lens;
                Shader.SetGlobalFloat("_LensOff", lens ? 0 : 1);
            }
            if (GUI.Button(new Rect(170,65,142,24), doppler ? "Doppler   ON" : "Doppler   OFF", _buttonStyle))
            {
                doppler = !doppler;
                Shader.SetGlobalFloat("_DopplerOff", doppler ? 0 : 1);
            }
            GUI.Label(new Rect(25,95,135,22), $"Rate  {simulation.Settings.timeScale:F2}x", _textStyle);
            simulation.Settings.timeScale = GUI.HorizontalSlider(new Rect(148,101,160,20), simulation.Settings.timeScale, 0, 1);
            if (GUI.Button(new Rect(25,121,136,26), orbit ? "Manual camera" : "Cinema orbit", _buttonStyle)) SetOrbit(!orbit);
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && tidalDisruption != null && tidalDisruption.CanLaunch;
            if (GUI.Button(new Rect(170,121,142,26), "Launch star", _buttonStyle)) tidalDisruption.LaunchFromHud();
            GUI.enabled = wasEnabled;
            if (simulation.Backend == SimulationBackend.GPUCompute &&
                GUI.Button(new Rect(25,152,136,24), simulation.Hydrodynamics ? "SPH   ON" : "SPH   OFF", _buttonStyle))
                simulation.Hydrodynamics = !simulation.Hydrodynamics;
            GUI.Label(new Rect(170,154,142,20), $"Captures  {simulation.TdeCaptureSequence}", _textStyle);
        }

        #if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private System.Collections.IEnumerator Start()
        {
            var args = System.Environment.GetCommandLineArgs();
            bool film = System.Array.IndexOf(args, "-orbitFilm") >= 0;
            bool probe = System.Array.IndexOf(args, "-orbitInspect") >= 0;
            bool trial = System.Array.IndexOf(args, "-orbitFluid") >= 0;
            if (!probe && !trial && !film && System.Array.IndexOf(args, "-orbitMeasure") < 0) yield break;
            recording = true;
            BlackholeInteractionState.DeterministicMode = true;
            Debug.Log($"Orbit capture: {Application.unityVersion}, {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, {Screen.width} x {Screen.height}");
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            var end = new WaitForEndOfFrame();
            for (int i=0; i<100; i++) yield return end;
            if (probe)
            {
                // Intentionally synchronous readback, isolated from the timing run.
                simulation.FixedOrbitStep = true;
                var cloud = new Particle[4096];
                var report = new System.Text.StringBuilder("sph,step,active,rms_radius,max_speed\n");
                foreach (bool fluid in new[]{ false, true })
                {
                    simulation.ConfigureForBenchmark(SimulationBackend.GPUCompute, 100000);
                    simulation.Hydrodynamics = fluid;
                    if (!simulation.TryInjectTdeStar(new Vector3(7,0,-3), 1847)) { Application.Quit(5); yield break; }
                    for (int i=1; i<=840; ++i)
                    {
                        yield return end;
                        if (i%60 != 0) continue;
                        simulation.ParticleBuffer.GetData(cloud, 0, simulation.ParticleCount-cloud.Length, cloud.Length);
                        int n=0;
                        Vector3 mean=Vector3.zero;
                        double m2=0;
                        float speed=0;
                        foreach (var particle in cloud)
                        {
                            if ((particle.flagsAndSeed & 0x80000000u)==0) continue;
                            Vector3 pos=particle.position;
                            Vector3 vel=particle.velocity;
                            if (!float.IsFinite(pos.sqrMagnitude+vel.sqrMagnitude)) { Application.Quit(6); yield break; }
                            Vector3 delta=pos-mean;
                            mean+=delta/++n;
                            m2+=Vector3.Dot(delta,pos-mean);
                            speed=Mathf.Max(speed,vel.magnitude);
                        }
                        if (speed > 10f) { Debug.LogError("Stellar sink instability"); Application.Quit(7); yield break; }
                        double rms=n>0?System.Math.Sqrt(m2/n):0;
                        report.AppendLine(System.FormattableString.Invariant($"{fluid},{i},{n},{rms:F6},{speed:F6}"));
                    }
                }
                System.IO.File.WriteAllText("cloud.csv",report.ToString());
            }
            else if (trial)
            {
                simulation.FixedOrbitStep = true;
                var samples = new System.Text.StringBuilder("fluid,step,gpu_ms,interval_ms\n");
                foreach (bool fluid in new[]{false,true,true,false})
                {
                    simulation.ConfigureForBenchmark(SimulationBackend.GPUCompute, 100000);
                    simulation.Hydrodynamics = fluid;
                    for (int i=0; i<45; i++) yield return end;
                    if (!simulation.TryInjectTdeStar(new Vector3(7,0,-3),1847))
                    {
                        Application.Quit(4);
                        yield break;
                    }
                    for (int i=0; i<840; i++)
                    {
                        yield return end;
                        samples.AppendLine(System.FormattableString.Invariant($"{fluid},{i},{gpu:F6},{Time.unscaledDeltaTime*1000:F6}"));
                    }
                    Debug.Log($"SPH {fluid}, total horizon events {simulation.TdeCaptureSequence}");
                }
                System.IO.File.WriteAllText("fluid.csv", samples.ToString());
            }
            else if (film)
            {
                Time.captureFramerate = 24;
                SetOrbit(true);
                System.IO.Directory.CreateDirectory("frames");
                for (int i=0; i<360; i++)
                {
                    if (i==32) Debug.Log("Star injected: " + simulation.TryInjectTdeStar(new Vector3(7,0,-3), 1847));
                    yield return end;
                    var image = ScreenCapture.CaptureScreenshotAsTexture();
                    if (image == null) { Debug.LogError("No visible render surface"); Application.Quit(3); yield break; }
                    System.IO.File.WriteAllBytes($"frames/{i:D4}.jpg", image.EncodeToJPG(95));
                    Destroy(image);
                }
                Debug.Log($"Horizon events: {simulation.TdeCaptureSequence}");
            }
            else
            {
                Time.captureFramerate = 0;
                var rows = new System.Text.StringBuilder("backend,particles,frame,gpu_frame_ms,cpu_step_ms,frame_ms\n");
                foreach (var backend in new[]{SimulationBackend.CPUBurstJobs, SimulationBackend.GPUCompute})
                {
                    simulation.ConfigureForBenchmark(backend, 100000);
                    if (simulation.Backend != backend) { Application.Quit(2); yield break; }
                    for (int i=0; i<150; i++) yield return end;
                    for (int i=0; i<240; i++)
                    {
                        yield return end;
                        rows.AppendLine(System.FormattableString.Invariant($"{simulation.Backend},{simulation.ParticleCount},{i},{gpu:F6},{simulation.LastTotalCpuStepMilliseconds:F6},{Time.unscaledDeltaTime*1000:F6}"));
                    }
                }
                System.IO.File.WriteAllText("timings.csv", rows.ToString());
            }
            Application.Quit();
        }
        #endif

        private void EnsureStyles()
        {
            if (_panelStyle != null)
                return;

            _panelTexture = new Texture2D(3, 3, TextureFormat.RGBA32, false)
            {
                name = "Blackhole HUD Panel",
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            Color fill = new Color(8f / 255f, 12f / 255f, 20f / 255f, 0.88f);
            Color border = new Color(0.21f, 0.34f, 0.48f, 0.95f);
            for (int y = 0; y < 3; y++)
            for (int x = 0; x < 3; x++)
                _panelTexture.SetPixel(x, y, x == 1 && y == 1 ? fill : border);
            _panelTexture.Apply(false, true);
            _panelStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                padding = new RectOffset(1, 1, 1, 1),
                border = new RectOffset(1, 1, 1, 1),
                normal = { background = _panelTexture, textColor = Color.white },
                hover = { background = _panelTexture, textColor = Color.white },
                active = { background = _panelTexture, textColor = Color.white },
                focused = { background = _panelTexture, textColor = Color.white }
            };
            _textStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 12,
                wordWrap = false,
                richText = false,
                normal = { textColor = Color.white }
            };
            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.69f, 0.88f, 1f) },
                hover = { textColor = Color.white },
                active = { textColor = Color.white }
            };
        }

        private void OnDestroy()
        {
            if (_panelTexture != null)
                Destroy(_panelTexture);
        }

    }
}
