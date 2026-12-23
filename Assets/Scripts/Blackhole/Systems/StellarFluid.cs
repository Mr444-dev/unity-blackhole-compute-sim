using UnityEngine;

namespace OmniTwin.BlackholeSimulation.Systems
{
    // Each pass reads a complete snapshot before updating any velocity.
    internal sealed class StellarFluid : System.IDisposable
    {
        private GraphicsBuffer density, force, cells;
        private RenderTexture field;
        private int densityPass, forces, kick, clear, deposit, resolve;
        public bool Active { get; private set; }

        private void Bind(ComputeShader shader, GraphicsBuffer particles, int start)
        {
            if (density == null)
            {
                density = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 4096, 4);
                force = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 4096, 16);
                cells = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 128 * 32 * 128, 4);
                field = new RenderTexture(128, 32, 0, RenderTextureFormat.RFloat) {
                    dimension = UnityEngine.Rendering.TextureDimension.Tex3D, volumeDepth = 128,
                    enableRandomWrite = true, wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                field.Create();
                densityPass = shader.FindKernel("Density");
                forces = shader.FindKernel("Forces");
                kick = shader.FindKernel("Kick");
                clear = shader.FindKernel("ClearVolume");
                deposit = shader.FindKernel("Deposit");
                resolve = shader.FindKernel("ResolveVolume");
            }
            shader.SetInt("_StarStart", start);
            shader.SetBuffer(deposit, "_Particles", particles);
        }

        public void Advance(ComputeShader shader, GraphicsBuffer particles, int start, float dt)
        {
            Bind(shader, particles, start);
            shader.SetBuffer(densityPass, "_Particles", particles);
            shader.SetBuffer(densityPass, "_Density", density);
            shader.Dispatch(densityPass, 32, 1, 1);
            shader.SetBuffer(forces, "_Particles", particles);
            shader.SetBuffer(forces, "_Density", density);
            shader.SetBuffer(forces, "_Force", force);
            shader.Dispatch(forces, 32, 1, 1);
            shader.SetFloat("_FluidStep", dt);
            shader.SetBuffer(kick, "_Particles", particles);
            shader.SetBuffer(kick, "_Force", force);
            shader.Dispatch(kick, 32, 1, 1);
        }

        public void Draw(ComputeShader shader, GraphicsBuffer particles, int start, bool enabled)
        {
            Active = enabled;
            if (!enabled) return;
            Bind(shader, particles, start);
            shader.SetBuffer(clear, "_Cells", cells);
            shader.Dispatch(clear, 16, 8, 16);
            shader.SetBuffer(deposit, "_Cells", cells);
            shader.Dispatch(deposit, 32, 1, 1);
            shader.SetBuffer(resolve, "_Cells", cells);
            shader.SetTexture(resolve, "_Field", field);
            shader.Dispatch(resolve, 16, 8, 16);
            Shader.SetGlobalTexture("_StellarField", field);
        }

        public void Dispose()
        {
            Active = false;
            density?.Dispose();
            force?.Dispose();
            cells?.Dispose();
            density = force = cells = null;
            if (field == null) return;
            Shader.SetGlobalTexture("_StellarField", null);
            field.Release();
            Object.Destroy(field);
            field = null;
        }
    }
}
