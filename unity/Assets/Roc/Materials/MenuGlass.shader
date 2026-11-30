Shader "Roc/MenuGlass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _ExpressionsTex ("Expressions", 2D) = "black" {}
        _WarmMaskTex ("Warm Face Mask", 2D) = "black" {}
        _FangMaskTex ("Fang Mouth Mask", 2D) = "black" {}
        _ShadowAlphaTex ("Shadow Alpha", 2D) = "black" {}
        _GlassScopeTex ("Glass Scope", 2D) = "white" {}
        _Light ("Light UV + Strength + Glass", Vector) = (0.5, 0.5, 0, 0)
        _SnakeShadow ("Snake Shadow XY Opacity", Vector) = (0, 0, 0, 0)
        _SheepShadow ("Sheep Shadow XY Opacity", Vector) = (0, 0, 0, 0)
        _RabbitShadow ("Rabbit Shadow XY Opacity", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            sampler2D _ExpressionsTex;
            sampler2D _WarmMaskTex;
            sampler2D _FangMaskTex;
            sampler2D _ShadowAlphaTex;
            sampler2D _GlassScopeTex;
            float4 _Light;
            float4 _SnakeShadow;
            float4 _SheepShadow;
            float4 _RabbitShadow;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.color = v.color;
                return o;
            }

            float hash21(float2 n) { return frac(sin(dot(n, float2(127.1, 311.7))) * 43758.5453); }

            // Point-in-convex-quad helper for the 3 angled glass panes (top-down yTop = 1 - uv.y)
            float inPane(float2 p, float xTopL, float xTopR, float xBotR, float xBotL)
            {
                float t = saturate(p.y / 0.871);
                float leftEdge = lerp(xTopL, xBotL, t);
                float rightEdge = lerp(xTopR, xBotR, t);
                float insideX = smoothstep(leftEdge - 0.004, leftEdge + 0.004, p.x) * (1.0 - smoothstep(rightEdge - 0.004, rightEdge + 0.004, p.x));
                float insideY = 1.0 - smoothstep(0.865, 0.875, p.y);
                return insideX * insideY;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 topUv = float2(uv.x, 1.0 - uv.y); // top-left origin matching CSS
                float2 lightUv = float2(_Light.x, _Light.y); // Unity bottom-left UV
                float lightOn = saturate(_Light.z);
                float glassNear = saturate(_Light.w);

                // Base cover illustration + subtle red-brush handled below
                float3 col = tex2D(_MainTex, uv).rgb;

                // Distance in aspect-corrected cover coordinates (aspect 1672/941 = 1.7768)
                float2 delta = float2((uv.x - lightUv.x), (uv.y - lightUv.y) / 1.7768);
                float dist = length(delta);
                float focusR = 0.16; // 16cqw matching title-prism.css

                // 1. Face expression edits (warm faces soften under light, snake fangs reveal under light)
                float4 expr = tex2D(_ExpressionsTex, uv);
                float warmRegion = tex2D(_WarmMaskTex, uv).a;
                float fangRegion = tex2D(_FangMaskTex, uv).a;
                float innerSpot = 1.0 - smoothstep(focusR * 0.45, focusR * 0.77, dist);
                float warmAlpha = warmRegion * lerp(1.0, 1.0 - lightOn, innerSpot);
                float fangAlpha = fangRegion * lightOn * innerSpot;
                col = lerp(col, expr.rgb, saturate(warmAlpha * expr.a));
                col = lerp(col, expr.rgb, saturate(fangAlpha * expr.a));

                // 2. Cast shadows on the glass behind the 3 characters
                float glassScope = tex2D(_GlassScopeTex, uv).a;
                float selfSil = tex2D(_ShadowAlphaTex, uv).a;
                float shadowBgMask = saturate(glassScope * (1.0 - selfSil));
                float beamMask = 1.0 - smoothstep(0.20 * 0.45, 0.20, dist);
                float castSum = 0.0;
                if (topUv.x >= 0.30 && topUv.x <= 0.62)
                {
                    float2 suv = uv - float2(_SnakeShadow.x, -_SnakeShadow.y);
                    float s = (tex2D(_ShadowAlphaTex, suv).a + tex2D(_ShadowAlphaTex, suv + float2(0.003, 0)).a + tex2D(_ShadowAlphaTex, suv - float2(0.003, 0)).a) / 3.0;
                    castSum = max(castSum, s * _SnakeShadow.z);
                }
                if (topUv.x >= 0.44 && topUv.x <= 0.83)
                {
                    float2 suv = uv - float2(_SheepShadow.x, -_SheepShadow.y);
                    float s = (tex2D(_ShadowAlphaTex, suv).a + tex2D(_ShadowAlphaTex, suv + float2(0.003, 0)).a + tex2D(_ShadowAlphaTex, suv - float2(0.003, 0)).a) / 3.0;
                    castSum = max(castSum, s * _SheepShadow.z);
                }
                if (topUv.x >= 0.74 && topUv.x <= 1.0)
                {
                    float2 suv = uv - float2(_RabbitShadow.x, -_RabbitShadow.y);
                    float s = (tex2D(_ShadowAlphaTex, suv).a + tex2D(_ShadowAlphaTex, suv + float2(0.003, 0)).a + tex2D(_ShadowAlphaTex, suv - float2(0.003, 0)).a) / 3.0;
                    castSum = max(castSum, s * _RabbitShadow.z);
                }
                float castAlpha = saturate(castSum * shadowBgMask * beamMask);
                col = lerp(col, float3(0.016, 0.024, 0.039), castAlpha);

                // 3. Static ambient reflections at top/bottom of the 3 angled glass panes (screen blend)
                float topGrad = 1.0 - smoothstep(0.0, 0.34, topUv.y);
                float botGrad = smoothstep(0.60, 0.76, topUv.y) * (1.0 - smoothstep(0.76, 0.87, topUv.y));
                float pLeft = inPane(topUv, 0.393, 0.613, 0.472, 0.165);
                float pMid = inPane(topUv, 0.622, 0.846, 0.748, 0.481);
                float pRight = inPane(topUv, 0.854, 1.000, 1.000, 0.756);
                float3 paneLight =
                    pLeft * (float3(0.70, 0.76, 0.82) * topGrad * 0.17 + float3(0.34, 0.53, 0.56) * botGrad * 0.17) +
                    pMid * (float3(0.95, 0.85, 0.77) * topGrad * 0.40 + float3(0.65, 0.73, 0.80) * botGrad * 0.20) +
                    pRight * (float3(0.55, 0.69, 0.80) * topGrad * 0.35 + float3(0.56, 0.70, 0.82) * botGrad * 0.17);
                paneLight *= glassScope;
                col = 1.0 - (1.0 - col) * (1.0 - saturate(paneLight));

                // 4. Interactive prismatic glass optics masked by glass-light-scope (screen blend)
                float2 optOffset = (uv - lightUv) * float2(1.75, 1.0);
                float radius = length(optOffset);
                float beam = exp(-radius * radius * 24.0) * 0.58 * lightOn;
                float axis = uv.x - uv.y * 0.177;
                float seam = min(abs(axis - 0.390), min(abs(axis - 0.594), abs(axis - 0.805)));
                float nearFacets = exp(-seam * 88.0);
                float stripe = exp(-abs(axis - 0.52) * 20.0);
                float lattice = smoothstep(0.48, 0.96, hash21(floor(float2(axis, uv.y) * float2(165.0, 86.0))));
                float3 spectrum = 0.54 + 0.36 * cos((axis * 77.0 + uv.y * 4.0) + float3(0.0, 2.14, 4.17));
                float sparks = nearFacets * lattice * smoothstep(0.42, 0.12, radius) * 0.34 * lightOn;
                float3 prismTint = lerp(float3(0.88, 0.89, 0.92), spectrum, saturate(nearFacets + stripe * 0.52));
                float prismStrength = saturate((beam * 0.42 + sparks + stripe * 0.04 * lightOn) * glassScope * lerp(0.35, 1.0, glassNear));
                col = 1.0 - (1.0 - col) * (1.0 - prismTint * prismStrength);

                // 5. Subtle warm cursor spotlight sheen (screen blend matching .prism-art::after)
                float glow = (1.0 - smoothstep(0.0, focusR * 0.77, dist)) * 0.20 * lightOn;
                float3 glowCol = float3(1.0, 0.968, 0.902) * glow;
                col = 1.0 - (1.0 - col) * (1.0 - glowCol);

                // 6. Darkening spotlight overlay (.prism-shadow: 0.52 outside, clears to 0 inside spotlight)
                float spotCore = 0.52 - 0.52 * lightOn;
                float spotMid = 0.52 - 0.495 * lightOn;
                float spotEdge = 0.52 - 0.21 * lightOn;
                float dNorm = saturate(dist / focusR);
                float darkAlpha = dNorm < 0.30
                    ? lerp(spotCore, spotMid, dNorm / 0.30)
                    : (dNorm < 0.73 ? lerp(spotMid, spotEdge, (dNorm - 0.30) / 0.43) : lerp(spotEdge, 0.52, (dNorm - 0.73) / 0.27));
                col *= (1.0 - darkAlpha);

                // 7. Gentle left/bottom vignette (.prism-vignette)
                float vigL = (1.0 - smoothstep(0.0, 0.36, topUv.x)) * 0.05;
                float vigB = smoothstep(0.85, 1.0, topUv.y) * 0.10;
                col *= (1.0 - saturate(vigL + vigB));

                return fixed4(col, i.color.a);
            }
            ENDCG
        }
    }
}
