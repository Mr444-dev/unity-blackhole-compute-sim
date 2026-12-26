// Optional Windows player probe. D3D11 immediate context calls stay on Unity's render thread.
#include <d3d11.h>
#include <wrl/client.h>
#include <atomic>
using Microsoft::WRL::ComPtr;
#define API extern "C" __declspec(dllexport)
namespace {
constexpr int N = 720;
struct Sample {
    ComPtr<ID3D11Query> clock, start, split, finish;
    UINT64 ticks[4]{};
};
Sample samples[N];
ComPtr<ID3D11DeviceContext> context;
std::atomic<int> ready{0};

void __stdcall Render(int event) {
    if (!context || event < 0) return;
    if (event < 3*N) {
        auto& s = samples[event/3];
        switch (event%3) {
        case 0: context->Begin(s.clock.Get()); context->End(s.start.Get()); break;
        case 1: context->End(s.split.Get()); break;
        case 2: context->End(s.finish.Get()); context->End(s.clock.Get()); break;
        }
        return;
    }
    // Drain after the measurement window, never spin or flush between dispatches.
    for (int i=ready.load(); i<N; ++i) {
        auto& s = samples[i];
        D3D11_QUERY_DATA_TIMESTAMP_DISJOINT d{};
        auto read = [](ID3D11Query* q, auto& value) {
            return context->GetData(q, &value, sizeof(value), D3D11_ASYNC_GETDATA_DONOTFLUSH) == S_OK;
        };
        if (!read(s.clock.Get(), d) || !read(s.start.Get(), s.ticks[0]) ||
            !read(s.split.Get(), s.ticks[1]) || !read(s.finish.Get(), s.ticks[2])) return;
        s.ticks[3] = d.Disjoint ? 0 : d.Frequency;
        ready.store(i+1);
    }
    for (auto& s : samples) {
        s.clock.Reset(); s.start.Reset(); s.split.Reset(); s.finish.Reset();
    }
    context.Reset();
}
}

using Callback = void (__stdcall*)(int);
API Callback InitClock(ID3D11Resource* texture) {
    if (!texture || context) return nullptr;
    ComPtr<ID3D11Device> device;
    texture->GetDevice(&device);
    auto create = [&](D3D11_QUERY kind, ComPtr<ID3D11Query>& q) {
        D3D11_QUERY_DESC desc{kind,0};
        return SUCCEEDED(device->CreateQuery(&desc,q.ReleaseAndGetAddressOf()));
    };
    for (auto& s : samples) {
        if (!create(D3D11_QUERY_TIMESTAMP_DISJOINT,s.clock) ||
            !create(D3D11_QUERY_TIMESTAMP,s.start) || !create(D3D11_QUERY_TIMESTAMP,s.split) ||
            !create(D3D11_QUERY_TIMESTAMP,s.finish)) return nullptr;
    }
    ready.store(0);
    device->GetImmediateContext(&context);
    return Render;
}
API int ReadClock(int i, UINT64* values) {
    if (!values || i<0 || i>=ready.load()) return 0;
    for(int k=0;k<4;++k) values[k]=samples[i].ticks[k];
    return 1;
}
