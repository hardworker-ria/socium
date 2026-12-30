Shader "Socium/YardLit"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "YardForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct InData
            {
                float4 pos : POSITION;
                float3 n : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct OutData
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half3 albedo : TEXCOORD2;
            };
            OutData Vert(InData v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                OutData o;
                o.world = TransformObjectToWorld(v.pos.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.n);
                o.albedo = v.color.rgb;
                return o;
            }
            float _Daylight, _Wind, _HomePower;
            float4 _Town;
            float warmth(float3 pos,float3 centre,float radius)
            {
                float3 d=(pos-centre)/radius;
                return 1./(1.+dot(d,d));
            }
            float hash(float2 p) {
                float3 u=frac(float3(p.xyx)*float3(.1031,.1030,.0973));
                u+=dot(u,u.yzx+33.33);
                return frac((u.x+u.y)*u.z);
            }
            float grain(float2 st) {
                float2 g=floor(st), f=frac(st);
                f=f*f*(3.-2.*f);
                return lerp(lerp(hash(g),hash(g+float2(1.,0.)),f.x),
                    lerp(hash(g+float2(0.,1.)),hash(g+float2(1.,1.)),f.x),f.y);
            }
            float3 surface(float3 c,float3 p,float3 n) {
                float2 uv=abs(n.y)>.54?p.xz:abs(n.x)>.54?p.zy:p.xy;
                float fine=grain(uv*62.)-.5;
                float m=grain(uv*4.)-.5;
                if(p.y<.001) {
                    float soil=grain(p.xz*.87)+.33*m+.21*fine;
                    float path=1.-smoothstep(.72,1.54,abs(p.x-11.45)+.25*m);
                    float dirt=smoothstep(.55,1.08,soil+.41*path);
                    c=lerp(c,float3(.48,.387,.284),dirt);
                    c*=.81+.41*m+.12*(soil-.5)+.39*fine;
                } else if(p.y<.054 && p.y>.03 && abs(n.y)>.74) {
                    if(p.z>11. && p.z<16. && p.x>=8. && p.x<=15.) {
                        float rings=grain(float2(1.5*p.x,128.*p.z+1.37*m));
                        c*=.85+.22*(rings-.5)+.12*fine+.11*m;
                    } else c*=.84+.23*fine+.18*m;
                } else if(p.y>.1) {
                    c*=1.+.055*fine+.042*m;
                    if(abs(n.y)<.2 && c.r>.57 && abs(c.r-c.g)<.11)
                        c*=.98+.09*m+.1*fine;
                }
                return c;
            }
            float3 evening(float3 c,float3 p,float day) {
                float3 delta=p-float3(14.5,1.63,15.5);
                float3 work=p-float3(9.54,1.84,15.);
                float lamp=1./(1.+.39*dot(delta,delta))+.75/(1.+.56*dot(work,work));
                float3 night=float3(.29,.393,.585)+float3(1.3,.81,.32)*lamp*_HomePower;
                return c*lerp(night,float3(1.,1.,1.),day);
            }
            half4 Frag(OutData i) : SV_Target
            {
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 n = normalize(i.normal);
                half3 fill = lerp(half3(.56,.47,.44),half3(.80,.86,.92),n.y*.5+.5);
                half3 light = fill + half3(.35,.29,.19)*saturate(dot(n,sun.direction))*sun.shadowAttenuation;
                light += half3(.12,.085,.056)*saturate(dot(n,normalize(half3(.6,.15,.4))));
                half3 col=saturate(evening(surface(i.albedo,i.world,n)*light,i.world,_Daylight));
                if(_Town.x>.5)
                {
                    float3 p=i.world;
                    float station=_Town.w*warmth(p,float3(24.5,.84,11.02),1.96)*(1.12+.071*sin(_Wind*9.));
                    float lamp=_Town.z*warmth(p,float3(26.5,3.8,4.15),1.3);
                    float cone=0.1+max(0.,3.97-p.y)*.87;
                    lamp+=_Town.z*.83*(1.-smoothstep(.2*cone,cone,distance(p.xz,float2(26.5,4.15))));
                    if(p.y<.08 && p.z<8.) col*=lerp(float3(1.,1.,1.),float3(.63,.77,.9),_Town.y);
                    col=floor(saturate(col)*26.+.5)/26.;
                    col+=half3(.94,.52,.13)*(.146+i.albedo)*(.95-.62*_Daylight)*(station+lamp);
                    float2 screen=i.pos.xy;
                    screen.x-=screen.y*.24;
                    float2 drops=screen/float2(12.,32.)+float2(0.,_Wind*22.);
                    float rain=frac(sin(dot(floor(drops),float2(78.23,187.31)))*41391.);
                    col+=_Town.y*.11*step(.67,rain)*(1.-smoothstep(.0,.11,abs(frac(drops.x)-rain*.83)));
                    col=saturate(col);
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                    col=SRGBToLinear(col);
                #endif
                return half4(col,1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
    }
}
