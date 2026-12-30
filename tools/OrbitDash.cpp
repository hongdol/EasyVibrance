// Standalone D3D11 replay. See Performance.ko.md for build, load and capture options.
#include <cstdio>
#include <cstring>
#include <d3d11.h>
#include <d3dcompiler.h>
#include <windows.h>
#include <wrl/client.h>
using Microsoft::WRL::ComPtr;
#define CHECK_HR(x) do { if (FAILED(x)) return __LINE__; } while (false)

int WINAPI WinMain(HINSTANCE inst, HINSTANCE, LPSTR arg, int)
{
    int duration = 0, work = 52;
    if (sscanf_s(arg, "%d %d", &duration, &work) < 1 || duration < 1 || duration > 300 || work < 1 || work > 2048)
        return 2;
    SetProcessDPIAware();
    WNDCLASSA wc = {};
    wc.hInstance = inst;
    wc.lpszClassName = "EVRenderQA";
    wc.lpfnWndProc = DefWindowProcA;
    if (!RegisterClassA(&wc))
        return 4;
    auto w = CreateWindowA(wc.lpszClassName, "Orbit Dash  |  Direct3D 11  -  Replay",
                           WS_OVERLAPPED | WS_CAPTION | WS_SYSMENU, 80, 80, 820, 490, 0, 0, inst, 0);
    if (!w)
        return 4;
    DXGI_SWAP_CHAIN_DESC s = {};
    s.BufferCount = 2;
    s.BufferDesc.Width = 1280;
    s.BufferDesc.Height = 720;
    s.BufferDesc.Format = DXGI_FORMAT_R8G8B8A8_UNORM;
    s.SampleDesc.Count = 1;
    s.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
    s.OutputWindow = w;
    s.Windowed = TRUE;
    s.SwapEffect = DXGI_SWAP_EFFECT_FLIP_DISCARD;
    ComPtr<ID3D11Device> d;
    ComPtr<ID3D11DeviceContext> c;
    ComPtr<IDXGISwapChain> sc;
    CHECK_HR(
        D3D11CreateDeviceAndSwapChain(0, D3D_DRIVER_TYPE_HARDWARE, 0, 0, 0, 0, D3D11_SDK_VERSION, &s, &sc, &d, 0, &c));
    ComPtr<ID3D11Texture2D> tex;
    CHECK_HR(sc->GetBuffer(0, IID_PPV_ARGS(&tex)));
    ComPtr<ID3D11RenderTargetView> rt;
    CHECK_HR(d->CreateRenderTargetView(tex.Get(), 0, &rt));
    const char *code = R"(

float4 vs(uint i : SV_VertexID) : SV_Position
{
    return float4(i == 2 ? 3 : -1, i == 1 ? 3 : -1, 0, 1);
}
cbuffer Time
{
    float t;
    float iterations;
};
float4 ps(float4 pos : SV_Position) : SV_Target
{
    float2 p = (pos.xy - float2(640, 360)) / 480;
    float a = 0;
    [loop] for (int i = 1; i < iterations; ++i)
    {
        p += 0.018 * sin(p.yx * 4 + t + i * .14);
        a += sin(p.x * 6 + p.y * i * .11 + t);
    }
    float3 col = float3(.11 + .05 * sin(a * .1), .19 + .08 * cos(a * .12), .29 + .08 * sin(a * .15));
    float2 uv = pos.xy / float2(1280, 720);
    float2 q = uv * float2(1.77778, 1);
    float l = abs(frac(uv.x * 3) - .5);
    col += float3(.12, .15, .18) * (1 - smoothstep(.48, .50, l));
    col += .12 * step(.994, frac(uv.y * 10 - t * 3));
    float clock = t / .3, level = floor(clock), phase = frac(clock);
    float lane = fmod(level * 2 + floor(level / 3), 3);
    float prev = fmod(max(0, level - 1) * 2 + floor(max(0, level - 1) / 3), 3);
    float x = (lerp(prev, lane, smoothstep(.02, .42, phase)) + .5) / 3;
    [unroll] for (int track = 0; track < 3; track++)
    {
        float2 r = q - float2((track + .5) * 1.77778 / 3, phase * 1.16 - .1);
        float dist = track == lane ? length(r) : length(max(abs(r) - float2(.104, .034), 0));
        float3 tint = track == lane ? float3(.98, .85, .25) : float3(1, .32, .26);
        float shape = track == lane ? .032 : .017;
        col += .25 * exp(-max(0, dist - shape) * 48) * tint;
        col = lerp(col, tint, 1 - smoothstep(shape - .002, shape + .002, dist));
    }
    float2 ship = q - float2(x * 1.77778, .78);
    col += float3(.13, .75, 1) * exp(-length(ship * float2(2, 1)) * 19);
    if (abs(ship.x) < .58 * (ship.y + .058) && ship.y < .025 + abs(ship.x) * .45)
        col = float3(.7, 1, 1);
    if (uv.y < .014)
        col = uv.x < frac((clock + .24) / 20) ? float3(.2, 1, .83) : float3(.05, .08, .1);
    return float4(col, 1);
}
)";
    ComPtr<ID3DBlob> v, p;
    CHECK_HR(D3DCompile(code, strlen(code), 0, 0, 0, "vs", "vs_5_0", 0, 0, &v, 0));
    CHECK_HR(D3DCompile(code, strlen(code), 0, 0, 0, "ps", "ps_5_0", 0, 0, &p, 0));
    ComPtr<ID3D11VertexShader> vs;
    ComPtr<ID3D11PixelShader> ps;
    CHECK_HR(d->CreateVertexShader(v->GetBufferPointer(), v->GetBufferSize(), 0, &vs));
    CHECK_HR(d->CreatePixelShader(p->GetBufferPointer(), p->GetBufferSize(), 0, &ps));
    D3D11_BUFFER_DESC b = {16, D3D11_USAGE_DEFAULT, D3D11_BIND_CONSTANT_BUFFER};
    ComPtr<ID3D11Buffer> buf;
    CHECK_HR(d->CreateBuffer(&b, 0, &buf));
    c->PSSetConstantBuffers(0, 1, buf.GetAddressOf());
    c->VSSetShader(vs.Get(), 0, 0);
    c->PSSetShader(ps.Get(), 0, 0);
    D3D11_VIEWPORT vp = {0, 0, 1280, 720, 0, 1};
    c->RSSetViewports(1, &vp);
    c->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
    // Win32 can override the first show request with the launcher startup state.
    ShowWindow(w, SW_HIDE);
    ShowWindow(w, SW_SHOW);

    LARGE_INTEGER freq;
    QueryPerformanceFrequency(&freq);
    static __int64 times[150000];
    static __int64 returned[150000];
    static int focus[150000];
    int n = 0;
    MSG msg = {};
    auto start = GetTickCount64();
    while (n < 150000 && IsWindow(w) && GetTickCount64() - start < 1000ull * duration)
    {
        while (PeekMessage(&msg, 0, 0, 0, PM_REMOVE))
        {
            if (msg.message == WM_KEYDOWN && msg.wParam == VK_ESCAPE)
                return 3;
            DispatchMessage(&msg);
        }
        if (!IsWindow(w))
            return 3;
        LARGE_INTEGER now;
        QueryPerformanceCounter(&now);
        float tm[4] = {n ? float(now.QuadPart - times[0]) * .3f / freq.QuadPart : 0.f, float(work)};
        c->UpdateSubresource(buf.Get(), 0, 0, tm, 0, 0);
        c->OMSetRenderTargets(1, rt.GetAddressOf(), 0);
        c->Draw(3, 0);
        focus[n] = (GetForegroundWindow() == w);
        LARGE_INTEGER enter, leave;
        QueryPerformanceCounter(&enter);
        HRESULT result = sc->Present(1, 0);
        QueryPerformanceCounter(&leave);
        if (result != S_OK) // An occluded window is not a valid performance run.
            return 6;
        times[n] = enter.QuadPart;
        returned[n] = leave.QuadPart;
        n++;
    }
    if (n == 150000)
        return 5;
    // The PID keeps successive trials separate. Never overwrite an earlier capture.
    char name[64];
    sprintf_s(name, "OrbitDash-%lu.csv", GetCurrentProcessId());
    FILE *f = nullptr;
    fopen_s(&f, name, "wx");
    if (!f)
        return 55;
    fprintf(f, "Ticks,Foreground,Frequency,PresentReturnTicks\n");
    for (int i = 0; i < n; i++)
        fprintf(f, "%lld,%d,%lld,%lld\n", times[i], focus[i], freq.QuadPart, returned[i]);
    bool failed = ferror(f) != 0;
    if (fclose(f) != 0 || failed)
        return 56;
    return 0;
}
