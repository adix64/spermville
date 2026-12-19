Shader "BatGizmo/Reef"
{
    Properties { _Clock("Current", Float)=0 }
    SubShader
    {
        Tags { "Queue"="Transparent-35" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Clock;
            struct V {float4 pos:SV_POSITION;half4 color:COLOR;};
            V vert(appdata_full p)
            {
                V o;
                float age=_Clock*2.85;
                float drift=saturate(-p.vertex.y-.24);
                p.vertex.x+=drift*.16*sin(2.7*p.vertex.y+age+p.vertex.z*3.1);
                p.vertex.z+=drift*.21*cos(p.vertex.y*2+age+p.vertex.x*4);
                o.pos=UnityObjectToClipPos(p.vertex);
                half3 n=UnityObjectToWorldNormal(p.normal);
                half3 eye=normalize(WorldSpaceViewDir(p.vertex));
                half lit=saturate(dot(n,half3(-.44,.68,.56)));
                half rim=pow(1-saturate(abs(dot(eye,n))),2.1);
                o.color=half4(p.color.rgb*(.58+.74*lit)+p.color.rgb*rim*1.85+rim*.09,p.color.a*(.78+.22*lit+.25*rim));
                return o;
            }
            half4 frag(V i):SV_Target {return i.color;}
            ENDHLSL
        }
    }
}