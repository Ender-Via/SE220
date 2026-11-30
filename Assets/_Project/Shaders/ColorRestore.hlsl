// Hồi màu theo bán kính (SRS FR-NAR-02, FR-NAR-04).
// Dùng chung cho shader fullscreen (ColorRestoreFullscreen.shader) và có hàm bọc cho
// Shader Graph Custom Function (ColorRestore_float) nếu nhóm muốn dựng lại bằng Shader Graph.
// Biến toàn cục do ColorRestoreController.cs đặt mỗi khung hình.

#ifndef WOODCUTTER_COLOR_RESTORE_INCLUDED
#define WOODCUTTER_COLOR_RESTORE_INCLUDED

#define CR_MAX_ZONES 16 // khớp ColorRestoreController.MaxZones

float  _CR_Enabled;              // 0 = tắt hiệu ứng (màn hình giữ màu gốc)
float4 _CR_CameraRect;           // xy = góc dưới-trái khung nhìn (thế giới), zw = kích thước
float4 _CR_Zones[CR_MAX_ZONES];  // xy = tâm, z = bán kính hiện tại
float  _CR_ZoneCount;
float4 _CR_Params;               // x = độ mềm mép, y = độ nhiễu mép, z = tần số nhiễu, w = hồi màu toàn cảnh 0–1
float4 _CR_GrayTint;             // rgb = màu nhuộm phần xám
float4 _CR_IceKeep;              // x = mức giữ xanh băng, y = tâm hue, z = bề rộng hue, w = lật trục Y

float CR_Hash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float CR_ValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float a = CR_Hash(i);
    float b = CR_Hash(i + float2(1, 0));
    float c = CR_Hash(i + float2(0, 1));
    float d = CR_Hash(i + float2(1, 1));
    float2 u = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

// Nhiễu 2 tầng, giá trị -1..1
float CR_EdgeNoise(float2 p)
{
    float n = CR_ValueNoise(p) * 0.65 + CR_ValueNoise(p * 2.7 + 17.0) * 0.35;
    return n * 2.0 - 1.0;
}

// Hue 0–1 và độ bão hòa 0–1
float2 CR_HueSat(float3 c)
{
    float mx = max(c.r, max(c.g, c.b));
    float mn = min(c.r, min(c.g, c.b));
    float delta = mx - mn;
    float sat = mx > 1e-5 ? delta / mx : 0.0;
    float hue = 0.0;
    if (delta > 1e-5)
    {
        if (mx == c.r)      hue = (c.g - c.b) / delta;
        else if (mx == c.g) hue = 2.0 + (c.b - c.r) / delta;
        else                hue = 4.0 + (c.r - c.g) / delta;
        hue = frac(hue / 6.0 + 1.0);
    }
    return float2(hue, sat);
}

// Mức có màu tại điểm thế giới: 0 = xám, 1 = màu gốc
float CR_RestoreMask(float2 worldPos)
{
    float softness = max(_CR_Params.x, 1e-3);
    float noise = CR_EdgeNoise(worldPos * _CR_Params.z) * _CR_Params.y;
    float mask = 0.0;

    int count = (int)min(_CR_ZoneCount, CR_MAX_ZONES);
    for (int i = 0; i < count; i++)
    {
        float4 z = _CR_Zones[i];
        if (z.z <= 0.0) continue;
        float d = distance(worldPos, z.xy) + noise;
        mask = max(mask, saturate((z.z - d) / softness));
    }
    return max(mask, saturate(_CR_Params.w));
}

// Phiên bản xám (trắng đen + giữ lại xanh băng)
float3 CR_Desaturate(float3 col)
{
    float lum = dot(col, float3(0.299, 0.587, 0.114));
    float3 gray = lum * _CR_GrayTint.rgb;

    float2 hs = CR_HueSat(col);
    float hueDist = abs(hs.x - _CR_IceKeep.y);
    hueDist = min(hueDist, 1.0 - hueDist); // hue là vòng tròn
    float keep = _CR_IceKeep.x * saturate(1.0 - hueDist / max(_CR_IceKeep.z, 1e-3)) * step(0.05, hs.y);
    return lerp(gray, col, keep);
}

float3 CR_Apply(float3 col, float2 worldPos)
{
    if (_CR_Enabled < 0.5) return col;
    float mask = CR_RestoreMask(worldPos);
    return lerp(CR_Desaturate(col), col, mask);
}

// UV màn hình (0–1, gốc dưới-trái) → tọa độ thế giới
float2 CR_ScreenUVToWorld(float2 uv)
{
    if (_CR_IceKeep.w > 0.5) uv.y = 1.0 - uv.y;
    return _CR_CameraRect.xy + uv * _CR_CameraRect.zw;
}

// Hàm cho Shader Graph Custom Function node (File mode, Name = ColorRestore)
void ColorRestore_float(float3 In, float2 WorldPos, out float3 Out)
{
    Out = CR_Apply(In, WorldPos);
}

void ColorRestoreScreen_float(float3 In, float2 ScreenUV, out float3 Out)
{
    Out = CR_Apply(In, CR_ScreenUVToWorld(ScreenUV));
}

#endif // WOODCUTTER_COLOR_RESTORE_INCLUDED
