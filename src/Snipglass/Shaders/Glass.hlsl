// fxc /T ps_2_0 /E main /O3 /Fo Glass.ps Glass.hlsl
sampler2D detail : register(s0);
sampler2D frost : register(s1);
float4 shape : register(c0);   // width, height, corner radius, shoulder width (DIPs)
float4 screen : register(c1);  // min.xy and extent.zw in desktop texture coordinates

float4 main(float2 uv : TEXCOORD) : COLOR
{
    // Distance and outward normal on a rounded rectangle, including the corner arcs.
    float2 p = (uv - 0.5) * shape.xy;
    float2 q = abs(p) - (0.5 * shape.xy - shape.z);
    float2 arc = max(q, 0);
    float radius = sqrt(max(dot(arc, arc), 0.0001));
    float2 normal = sign(p) * arc / radius;
    float depth = shape.z - radius;

    // Circular cross-section. Trace a perpendicular viewing ray into glass
    // (n = 1.50). tan(incident - transmitted) gives its lateral slope.
    float sinI = saturate(1 - depth / shape.w);
    float cosI = sqrt(1 - sinI * sinI);
    float sinT = sinI * (1.0 / 1.50);
    float cosT = sqrt(1 - sinT * sinT);
    float slope = (sinI * cosT - cosI * sinT) / (cosI * cosT + sinI * sinT);
    float shift = slope * shape.w * (1.95 + cosI);
    float2 sampleUV = screen.xy + screen.zw * (uv - normal * shift / shape.xy);
    float3 sharp = tex2D(detail, sampleUV).rgb;
    float3 soft = tex2D(frost, sampleUV).rgb;
    // Keep detail along the bent edge and soften the field behind the text.
    float clarity = smoothstep(0.06, 0.74, sinI);
    return float4(lerp(soft, sharp, clarity), 1);
}
