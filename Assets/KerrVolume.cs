using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class KerrVolume : MonoBehaviour
{
    const int Count = 64*64*32;
    ComputeShader shader;
    ComputeBuffer state, next, repaired, forces, errors;
    RenderTexture volume, frame;
    int seed, flux, advance, trace, step, frames;
    string folder;
    bool record, benchmark;
    IntPtr clock;
    const int Warmup = 240, Samples = 720;
    [System.Runtime.InteropServices.DllImport("KerrClock", CallingConvention = System.Runtime.InteropServices.CallingConvention.Cdecl)]
    static extern IntPtr InitClock(IntPtr texture);
    [System.Runtime.InteropServices.DllImport("KerrClock", CallingConvention = System.Runtime.InteropServices.CallingConvention.Cdecl)]
    static extern int ReadClock(int i, [System.Runtime.InteropServices.Out] ulong[] ticks);

    void DrainClock()
    {
        GL.IssuePluginEvent(clock, Samples*3);
        var t = new ulong[4];
        if (ReadClock(Samples-1,t)==0) {
            if (++frames > Warmup+Samples+300) {
                Debug.LogError("GPU query timeout");
                Application.Quit(2);
            }
            return;
        }
        var rows = new List<string>{"frame,start,split,end,hz"};
        for (int i=0;i<Samples;i++) {
            if (ReadClock(i,t)==0 || t[3]==0 || t[0]>=t[1] || t[1]>=t[2]) {
                Debug.LogError($"Invalid or disjoint GPU sample {i}");
                Application.Quit(3);
                return;
            }
            rows.Add(FormattableString.Invariant($"{i+Warmup},{t[0]},{t[1]},{t[2]},{t[3]}"));
        }
        Directory.CreateDirectory(folder);
        File.WriteAllLines(Path.Combine(folder,"gpu-ticks.csv"),rows);
        Debug.Log("GPU queries saved");
        Application.Quit();
    }
    readonly FrameTiming[] timing = new FrameTiming[1];
    readonly List<string> samples = new() { "frame,gpu_ms,interval_ms,timestamp" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!Has("-kerr")) return;
        foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            if (!root.GetComponent<Camera>()) root.SetActive(false);
        new GameObject("Kerr volume").AddComponent<KerrVolume>();
    }

    static bool Has(string key) => Array.IndexOf(Environment.GetCommandLineArgs(),key)>=0;

    void Start()
    {
        QualitySettings.vSyncCount=0;
        Application.targetFrameRate=-1;
        Application.runInBackground=true;
        record=Has("-recordKerr");
        benchmark=Has("-measureKerr");
        folder=Path.Combine(Application.persistentDataPath,"KerrLab");
        if(record||benchmark) Directory.CreateDirectory(folder);
        Debug.Log($"Kerr output {folder} {SystemInfo.graphicsDeviceName} {Screen.width}x{Screen.height}");
        shader=Resources.Load<ComputeShader>("Kerr");
        seed=shader.FindKernel("Seed");
        flux=shader.FindKernel("Flux");
        advance=shader.FindKernel("Advance");
        trace=shader.FindKernel("Trace");
        state=new ComputeBuffer(Count,32);
        next=new ComputeBuffer(Count,32);
        repaired=new ComputeBuffer(Count,32);
        forces=new ComputeBuffer(Count,120);
        errors=new ComputeBuffer(1,4);
        volume=new RenderTexture(64,64,0,RenderTextureFormat.ARGBFloat){
            dimension=TextureDimension.Tex3D,volumeDepth=32,enableRandomWrite=true,
            wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
        volume.Create();
        frame=new RenderTexture(Screen.width,Screen.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear){
            enableRandomWrite=true};
        frame.Create();
        if (Has("-gpuKerr")) {
            if (!record && !benchmark && SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11) {
                try { clock=InitClock(frame.GetNativeTexturePtr()); }
                catch (DllNotFoundException) { Debug.LogError("Build KerrClock.dll before using -gpuKerr"); }
            }
            if (clock==IntPtr.Zero) {
                Debug.LogError("Use -gpuKerr alone with the D3D11 player and KerrClock plug-in");
                enabled=false;
                Application.Quit(1);
                return;
            }
        }
        shader.SetVector("Size",new Vector4(frame.width,frame.height,0,0));
        shader.SetBuffer(flux,"Forces",forces);
        shader.SetBuffer(flux,"Errors",errors);
        shader.SetBuffer(flux,"Checked",repaired);
        shader.SetTexture(flux,"Volume",volume);
        shader.SetBuffer(advance,"Forces",forces);
        shader.SetTexture(trace,"Gas",volume);
        shader.SetTexture(trace,"Frame",frame);
    }

    void Update()
    {
        if (clock!=IntPtr.Zero && frames>=Warmup+Samples) { DrainClock(); return; }
        int marker=(frames-Warmup)*3;
        bool measure=clock!=IntPtr.Zero && marker>=0;
        if (measure) GL.IssuePluginEvent(clock, marker);
        if (step==240) step=0;
        if(step==0){
            errors.SetData(new uint[1]);
            shader.SetBuffer(seed,"State",state);
            shader.Dispatch(seed,16,16,8);
        }
        shader.SetBuffer(flux,"Old",state);
        shader.Dispatch(flux,16,16,8);
        shader.SetBuffer(advance,"Old",repaired);
        shader.SetBuffer(advance,"State",next);
        shader.Dispatch(advance,16,16,8);
        (state,next)=(next,state);
        if (measure) GL.IssuePluginEvent(clock, marker+1);
        shader.SetFloat("Phase",step/239f);
        shader.Dispatch(trace,(frame.width+7)/8,(frame.height+7)/8,1);
        if (measure) GL.IssuePluginEvent(clock, marker+2);
        if(record){
            var prior=RenderTexture.active;
            RenderTexture.active=frame;
            var img=new Texture2D(frame.width,frame.height,TextureFormat.RGB24,false,true);
            img.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0);
            File.WriteAllBytes(Path.Combine(folder,$"image{step:D3}.jpg"),img.EncodeToJPG(96));
            Destroy(img);
            RenderTexture.active=prior;
        }
        if(benchmark){
            FrameTimingManager.CaptureFrameTimings();
            if(FrameTimingManager.GetLatestTimings(1,timing)>0 && frames>=240)
                samples.Add(FormattableString.Invariant($"{frames},{timing[0].gpuFrameTime},{Time.unscaledDeltaTime*1000},{timing[0].frameStartTimestamp}"));
        }
        frames++;
        step++;
        if((record && (step==1||step%40==0)) || (benchmark && frames==960)){
            uint[] counts=new uint[1];
            errors.GetData(counts);
            Debug.Log($"Step {step} recovery failures {counts[0]}");
            var data=new float[Count*8];
            state.GetData(data);
            var bytes=new byte[data.Length*4];
            Buffer.BlockCopy(data,0,bytes,0,bytes.Length);
            File.WriteAllBytes(Path.Combine(folder,$"state{step}.bin"),bytes);
        }
        if(benchmark && frames==960) File.WriteAllLines(Path.Combine(folder,"performance.csv"),samples);
        if((benchmark && frames>=960)||(record && step>=240)) Application.Quit();
    }

    void OnGUI()
    {
        if(frame && Event.current.type==EventType.Repaint)
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),frame);
    }

    void OnDestroy()
    {
        repaired?.Release(); state?.Release(); next?.Release(); errors?.Release(); forces?.Release();
        if(volume)volume.Release();
        if(frame)frame.Release();
    }
}
