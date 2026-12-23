Shader "OmniTwin/Blackhole/Gravitational Lensing"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "BlackholeLensing"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _BlackholeLensingCenter;   // viewport xy, shadow radius, aspect ratio
            float4 _BlackholeLensingSettings; // volume enabled, outer radius, Rs, tan(vertical FOV/2)

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float3 Starfield(float2 uv)
            {
                float vertical = saturate(uv.y);
                float3 gradient = lerp(float3(0.003, 0.005, 0.014), float3(0.020, 0.035, 0.085), pow(vertical, 1.7));
                float2 grid = uv * float2(480.0, 270.0);
                float2 cell = floor(grid);
                float2 local = frac(grid);
                float seed = Hash21(cell);
                float2 starOffset = float2(Hash21(cell + 17.1), Hash21(cell + 53.7));
                float distanceSquared = dot(local - starOffset, local - starOffset);
                float starShape = exp(-distanceSquared * 90.0);
                float star = starShape * step(0.9965, seed);
                float brightStar = starShape * step(0.999, seed);
                float3 starColor = lerp(float3(0.36, 0.54, 1.0), float3(1.0, 0.82, 0.62), Hash21(cell + 91.3));
                return gradient + starColor * (star * 0.9 + brightStar * 2.5);
            }

            float _LensOff, _DopplerOff;
            TEXTURE3D(_StellarField);
            SAMPLER(sampler_StellarField);

            // Schwarzschild null geodesic in the ray plane, u = Rs / r.
            // Integrate in polar angle, including the radial turning point.
            float2 slope(float2 s) { return float2(s.y, s.x*(1.5*s.x-1)); }
            float2 rk4(float2 s,float h)
            {
                float2 a=slope(s), b=slope(s+0.5*h*a);
                float2 c=slope(s+0.5*h*b), d=slope(s+h*c);
                return s+(h/6)*(a+2*b+2*c+d);
            }

            float eddy(float2 p)
            {
                float2 i=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(Hash21(i),Hash21(i+float2(1,0)),f.x),
                    lerp(Hash21(i+float2(0,1)),Hash21(i+1),f.x),f.y);
            }

            float3 emission(float3 hitPos, float rs, float b, float axisY)
            {
                float r=length(hitPos)/rs;
                float phi=atan2(hitPos.z,hitPos.x);
                float spiral=5*phi + 11*log(r) + _Time.y*6*pow(abs(r/3),-1.5);
                // Periodic coordinates avoid an azimuth seam.
                float turn=phi+_Time.y*rsqrt(2*r*r*r)/rs;
                float2 q=float2(cos(turn),sin(turn));
                float a=eddy(q*4+r*5);
                float ripple=eddy(q*12+r*23+a*3);
                float detail=eddy(q*38+r*85+ripple*4);
                float bands=0.14+0.55*a*a+0.4*ripple+0.28*detail+0.12*sin(spiral+6*a);
                float heat=pow(abs(3/r),1.7);
                float shift=sqrt(max(0.01,1-1.5/r))/
                    max(0.35,1-(1-_DopplerOff)*axisY*b*rsqrt(2*r*r*r));
                float3 thermal=lerp(float3(1,.26,.067),float3(1,.88,.64),saturate(heat*shift));
                return thermal*bands*heat*shift*shift*shift*2.7;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv=input.texcoord;
                float3 scene=SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,uv).rgb;
                if (_LensOff>0.5 || unity_OrthoParams.w>0.5) return half4(scene,1);
                float rs=_BlackholeLensingSettings.z;
                float2 xy=(uv-_BlackholeLensingCenter.xy)*2*_BlackholeLensingSettings.w;
                xy.x*=_BlackholeLensingCenter.w;
                // URP's blit UV already carries the target orientation.
                float3 eye=_WorldSpaceCameraPos;
                float3 radial=normalize(eye);
                float3 tangent=normalize(mul((float3x3)UNITY_MATRIX_I_V,float3(xy+1e-8,0)));
                float u0=rs/length(eye);
                float cot=rcp(max(length(xy),1e-6));
                float2 state=float2(u0,u0*sqrt(saturate(1-u0))*cot);
                float b=rsqrt(state.y*state.y+u0*u0*(1-u0));
                float axisY=cross(radial,tangent).y;
                float angle=0, trans=1;
                float3 light=0, pos=eye;
                bool volume=_BlackholeLensingSettings.x>0.5;
                [loop] for(int i=0;i<320;i++)
                {
                    float r=rs/max(state.x,1e-6);
                    // Bound world-space distance near the cloud for volume integration.
                    float ds=volume && r<11.0 ? 0.135 : 0.95;
                    // Outside the emitting volume, integrate in angle all the
                    // way to u=0. A fixed world step never reaches infinity.
                    float h=state.y<0 && r>max(11.0,_BlackholeLensingSettings.y)
                        ? 0.075 : min(0.09,ds*b*rs/(r*r));
                    float2 next=rk4(state,h);
                    float sn,cs;
                    sincos(angle+h,sn,cs);
                    float3 direction=radial*cs+tangent*sn;
                    if(next.x<=0)
                    {
                        float exitAngle=angle+h*state.x/(state.x-next.x);
                        direction=radial*cos(exitAngle)+tangent*sin(exitAngle);
                        float2 sky=float2(atan2(direction.z,direction.x)*0.159155+.5,asin(clamp(direction.y,-1,1))*.31831+.5);
                        light+=trans*Starfield(sky)*.48;
                        break;
                    }
                    if(next.x>=1) break;
                    float3 endPos=direction*(rs/next.x);
                    if(volume && abs(pos.y)<2.6 && r<11)
                    {
                        float3 coord=(pos+endPos)*float3(.025,.1,.025)+.5;
                        if(all(coord>0)&&all(coord<1))
                        {
                            float rho=SAMPLE_TEXTURE3D_LOD(_StellarField,sampler_StellarField,coord,0).r;
                            float opacity=1-exp(-rho*length(endPos-pos)*.48);
                            light+=trans*opacity*lerp(float3(.065,.28,1.3),float3(2.4,3.8,5.2),saturate(.022*rho));
                            trans*=1-opacity;
                        }
                    }
                    if((pos.y>0)!=(endPos.y>0))
                    {
                        float3 hit=lerp(pos,endPos,pos.y/(pos.y-endPos.y));
                        float distance=length(hit);
                        if(distance>=3*rs && distance<_BlackholeLensingSettings.y)
                        {
                            float edge=smoothstep(3*rs,3.14*rs,distance)*(1-smoothstep(.78,1,distance/_BlackholeLensingSettings.y));
                            light+=trans*edge*emission(hit,rs,b,axisY);
                            trans*=1-.8*edge;
                        }
                    }
                    if(trans<.005)break;
                    angle+=h;
                    state=next;
                    pos=endPos;
                }
                // A faint raster layer retains the simulated disk grain and authored jet.
                float jet=saturate(scene.b-scene.r*1.6)*smoothstep(2.6,3,b);
                light+=float3(.12,.45,1.1)*jet*exp(-abs(xy.x)*90);
                float grain=saturate(scene.r-scene.b);
                light+=float3(.035,.02,.009)*grain*smoothstep(2.6,3,b);
                return half4(light,1);
            }

            ENDHLSL
        }
    }
}
