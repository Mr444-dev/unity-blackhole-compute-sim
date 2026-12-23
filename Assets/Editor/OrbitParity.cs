using System;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using OmniTwin.BlackholeSimulation.Core;

public static class OrbitParity
{
    // One dispatch group. Compare the actual kernel and CPU job away from
    // horizon crossings, where recycling would invalidate trajectory matching.
    [MenuItem("Tools/Blackhole/Compare CPU and GPU trajectories")]
    public static void Check()
    {
        if (!SystemInfo.supportsComputeShaders) throw new NotSupportedException("Compute required");
        const int count = 256, steps = 600;
        const float dt = 1f / 60f;
        using var storage = new NativeArray<Particle>(count, Allocator.Persistent);
        var cpu = storage;
        for (int i = 0; i < count; ++i)
        {
            float r = 3 + i / 32f;
            float a = i * 2.4f;
            float speed = math.sqrt(r) / (r - 0.65f);
            cpu[i] = new Particle {
                position = new float3(math.cos(a), 0, math.sin(a)) * r,
                velocity = new float3(-math.sin(a), 0, math.cos(a)) * speed
            };
        }
        var shader = AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/Shaders/Blackhole/BlackholeGravity.compute");
        int kernel = shader.FindKernel("IntegrateAndCull");
        int reset = shader.FindKernel("ResetIndirectArgs");
        using var buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count, 32);
        using var visible = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count, 4);
        using var hits = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, 4);
        using var args = new GraphicsBuffer(GraphicsBuffer.Target.Raw, 4, 4);
        buffer.SetData(cpu);
        hits.SetData(new uint[1]);
        shader.SetBuffer(kernel, "_Particles", buffer);
        shader.SetBuffer(kernel, "_VisibleIndices", visible);
        shader.SetBuffer(kernel, "_TdeCaptureCounter", hits);
        shader.SetBuffer(kernel, "_IndirectArgs", args);
        shader.SetBuffer(reset, "_IndirectArgs", args);
        shader.SetInt("_ParticleCount", count);
        shader.SetFloat("_GM", 1);
        shader.SetFloat("_Rs", 0.65f);
        shader.SetFloat("_OuterRadius", 11);
        shader.SetFloat("_DiskHalfThickness", 0.1f);
        shader.SetFloat("_Softening", 0.01f);
        shader.SetFloat("_DeltaTime", dt);
        shader.SetFloat("_MaximumStep", 0.05f);
        shader.SetVectorArray("_CameraFrustumPlanes", new Vector4[6]);
        shader.SetVector("_DiskScale", Vector3.one);
        shader.SetVector("_BlackholeOrigin", Vector3.zero);
        shader.SetFloat("_ParticleCullRadius", 0);
        var job = new ParticleIntegrationJob {
            Particles = cpu, Gravity = new RelativisticGravityMath(1, 0.65f, 0.01f, 0.05f),
            OuterRadius = 11, DiskHalfThickness = 0.1f, DeltaTime = dt
        };
        for (int i = 0; i < steps; i++)
        {
            job.FrameCount = (uint)i;
            job.Schedule(count, 64).Complete();
            shader.SetInt("_FrameCount", i);
            shader.Dispatch(reset, 1, 1, 1);
            shader.Dispatch(kernel, 1, 1, 1);
        }
        var gpu = new Particle[count];
        buffer.GetData(gpu);
        float max = 0, squared = 0;
        for (int i = 0; i < count; i++)
        {
            float error = math.distance(cpu[i].position, gpu[i].position);
            if (!math.isfinite(error)) throw new ArithmeticException("Nonfinite trajectory");
            max = math.max(max, error);
            squared += error * error;
        }
        Debug.Log(FormattableString.Invariant($"Orbit parity: n={count}, steps={steps}, position RMS={math.sqrt(squared/count):G9}, max={max:G9}, {SystemInfo.graphicsDeviceType}"));
        if (max > 0.001f) throw new InvalidOperationException("Position deviation exceeds 0.001 world units");
    }
}
