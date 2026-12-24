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
        shader.SetFloat("Phase",step/239f);
        shader.Dispatch(trace,(frame.width+7)/8,(frame.height+7)/8,1);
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
