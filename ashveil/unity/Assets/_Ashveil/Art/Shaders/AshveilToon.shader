// ASHVEIL — ombrage toon de la vertical slice.
// Trois bandes de lumière, ciel/sol hémisphérique, liseré, émission, flash de coup et contour par coque inversée.
// Couleur du sommet = couleur de la pièce ; alpha du sommet à 0 = pièce non éclairée (yeux, lames lumineuses).
// UV2.x = poids du contour de la pièce (0 = pas de contour).
// La lumière vient de variables globales posées par la View (_AshveilLight*) : le shader ne dépend d'aucune
// bibliothèque de pipeline et compile en URP comme en pipeline intégré (une sous-passe pour chacun).
Shader "Ashveil/Toon"
{
    Properties
    {
        _BaseColor ("Couleur", Color) = (1, 1, 1, 1)
        _EmissionColor ("Émission", Color) = (0, 0, 0, 0)
        _OutlineColor ("Contour", Color) = (0.05, 0.04, 0.08, 1)
        _OutlineWidth ("Épaisseur du contour (m)", Float) = 0.025
        _FlashColor ("Flash (a = force)", Color) = (1, 1, 1, 0)
        _FogAmount ("Part de brouillard", Range(0, 1)) = 1
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    float4 _BaseColor, _EmissionColor, _OutlineColor, _FlashColor;
    float _OutlineWidth, _FogAmount;

    // Posées par WorldPresenter (Shader.SetGlobal*).
    float4 _AshveilLightDir;      // direction vers la lumière, monde
    float4 _AshveilLightColor;
    float4 _AshveilSkyColor, _AshveilGroundColor;
    float4 _AshveilFogColor;
    float4 _AshveilFogParams;     // x = début, y = fin (mètres depuis la caméra)

    struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; float2 uv1 : TEXCOORD1; };
    struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 wp : TEXCOORD1; float4 color : COLOR; };

    float FogFactor(float3 wp)
    {
        float d = distance(wp, _WorldSpaceCameraPos);
        float range = max(_AshveilFogParams.y - _AshveilFogParams.x, 0.001);
        return saturate((d - _AshveilFogParams.x) / range) * _FogAmount;
    }

    v2f vertToon(appdata v)
    {
        v2f o;
        o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
        o.pos = mul(UNITY_MATRIX_VP, float4(o.wp, 1));
        o.n = UnityObjectToWorldNormal(v.normal);
        o.color = v.color;
        return o;
    }

    float4 fragToon(v2f i) : SV_Target
    {
        float3 n = normalize(i.n);
        float3 l = normalize(_AshveilLightDir.xyz + float3(0, 1e-4, 0));
        float3 v = normalize(_WorldSpaceCameraPos - i.wp);

        float ndl = dot(n, l);
        // Trois bandes, bords adoucis d'un pixel pour éviter l'escalier.
        float w = fwidth(ndl) + 1e-4;
        float band = lerp(0.22, 0.58, smoothstep(-0.15 - w, -0.15 + w, ndl));
        band = lerp(band, 1.0, smoothstep(0.38 - w, 0.38 + w, ndl));

        float3 hemi = lerp(_AshveilGroundColor.rgb, _AshveilSkyColor.rgb, n.y * 0.5 + 0.5);
        float3 albedo = _BaseColor.rgb * i.color.rgb;
        float3 col = albedo * (hemi * 0.6 + _AshveilLightColor.rgb * band * 0.8);

        float rim = pow(saturate(1 - dot(n, v)), 4) * smoothstep(-0.2, 0.4, ndl);
        col += rim * 0.35 * _AshveilSkyColor.rgb;
        col = lerp(albedo, col, i.color.a);
        col += _EmissionColor.rgb;
        col = lerp(col, _FlashColor.rgb, saturate(_FlashColor.a));
        col = lerp(col, _AshveilFogColor.rgb, FogFactor(i.wp));
        return float4(col, 1);
    }

    struct v2fo { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; };

    v2fo vertOutline(appdata v)
    {
        v2fo o;
        float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
        float3 wn = UnityObjectToWorldNormal(v.normal);
        float width = _OutlineWidth * v.uv1.x;
        wp += wn * width;
        o.wp = wp;
        o.pos = mul(UNITY_MATRIX_VP, float4(wp, 1));
        // Sans épaisseur, la coque est rejetée hors du volume de vue : aucun coût de pixel.
        if (width <= 0) o.pos = float4(0, 0, -2, 1);
        return o;
    }

    float4 fragOutline(v2fo i) : SV_Target
    {
        float3 col = lerp(_OutlineColor.rgb, _FlashColor.rgb, saturate(_FlashColor.a) * 0.5);
        col = lerp(col, _AshveilFogColor.rgb, FogFactor(i.wp));
        return float4(col, 1);
    }
    ENDCG

    // URP : passe principale + passe sans éclairage pour le contour.
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Toon"
            Tags { "LightMode" = "UniversalForward" }
            CGPROGRAM
            #pragma vertex vertToon
            #pragma fragment fragToon
            ENDCG
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            CGPROGRAM
            #pragma vertex vertOutline
            #pragma fragment fragOutline
            ENDCG
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask 0
            CGPROGRAM
            #pragma vertex vertToon
            #pragma fragment fragToon
            ENDCG
        }
    }

    // Pipeline intégré (projet sans URP).
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "Toon"
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma vertex vertToon
            #pragma fragment fragToon
            ENDCG
        }

        Pass
        {
            Name "Outline"
            Cull Front
            CGPROGRAM
            #pragma vertex vertOutline
            #pragma fragment fragOutline
            ENDCG
        }
    }

    Fallback Off
}
