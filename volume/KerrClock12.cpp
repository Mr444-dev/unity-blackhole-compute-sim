// Standalone Windows player only. Unity owns the list and the frame fence.
#include <d3d12.h>
#include <dxgi1_4.h>
#include <wrl/client.h>
#include <atomic>
#include "IUnityGraphics.h"
#include "IUnityGraphicsD3D12.h"
using Microsoft::WRL::ComPtr;
namespace {
constexpr int Count=720*3;
constexpr UINT64 Bytes=Count*sizeof(UINT64);
IUnityGraphicsD3D12v7* api=nullptr;
ComPtr<ID3D12QueryHeap> heap;
ComPtr<ID3D12Resource> buffer;
UINT64 ticks[Count]{}, fenceValue=0;
std::atomic<UINT64> frequency{0};
std::atomic<bool> complete{false};
int cursor=0;

bool Allocate() {
    auto* device=api->GetDevice();
    D3D12_QUERY_HEAP_DESC desc{D3D12_QUERY_HEAP_TYPE_TIMESTAMP,Count,0};
    D3D12_HEAP_PROPERTIES props{};
    props.Type=D3D12_HEAP_TYPE_READBACK;
    D3D12_RESOURCE_DESC resource{};
    resource.Dimension=D3D12_RESOURCE_DIMENSION_BUFFER;
    resource.Width=Bytes;
    resource.Height=resource.DepthOrArraySize=resource.MipLevels=resource.SampleDesc.Count=1;
    resource.Layout=D3D12_TEXTURE_LAYOUT_ROW_MAJOR;
    return device && SUCCEEDED(device->CreateQueryHeap(&desc,IID_PPV_ARGS(&heap))) &&
        SUCCEEDED(device->CreateCommittedResource(&props,D3D12_HEAP_FLAG_NONE,&resource,
            D3D12_RESOURCE_STATE_COPY_DEST,nullptr,IID_PPV_ARGS(&buffer)));
}

void UNITY_INTERFACE_API Mark(int id) {
    if (!api || complete || id<0) return;
    if (id==Count+1) {
        auto* queue=api->GetCommandQueue();
        UINT64 hz=0;
        if (queue && SUCCEEDED(queue->GetTimestampFrequency(&hz))) frequency=hz;
        return;
    }
    if (id!=cursor) return;
    if (id<Count) {
        UnityGraphicsD3D12RecordingState state{};
        if ((!id && !Allocate()) || !api->CommandRecordingState(&state) || !state.commandList) return;
        auto* list=state.commandList;
        list->EndQuery(heap.Get(),D3D12_QUERY_TYPE_TIMESTAMP,id);
        if (++cursor==Count) {
            list->ResolveQueryData(heap.Get(),D3D12_QUERY_TYPE_TIMESTAMP,0,Count,buffer.Get(),0);
            fenceValue=api->GetNextFrameFenceValue();
        }
        return;
    }
    const auto done=api->GetFrameFence()->GetCompletedValue();
    if (!frequency || done==UINT64_MAX || done<fenceValue) return;
    D3D12_RANGE read{0,Bytes}, noWrites{0,0};
    void* ptr=nullptr;
    if (FAILED(buffer->Map(0,&read,&ptr))) return;
    memcpy(ticks,ptr,Bytes);
    buffer->Unmap(0,&noWrites);
    complete=true;
}
}
extern "C" void UNITY_INTERFACE_EXPORT UNITY_INTERFACE_API UnityPluginLoad(IUnityInterfaces* interfaces) {
    api=interfaces->Get<IUnityGraphicsD3D12v7>();
    if (api) {
        UnityD3D12PluginEventConfig config{kUnityD3D12GraphicsQueueAccess_Allow,0,false};
        api->ConfigureEvent(Count+1,&config);
    }
}
extern "C" void UNITY_INTERFACE_EXPORT UNITY_INTERFACE_API UnityPluginUnload() {
    buffer.Reset(); heap.Reset(); api=nullptr;
}
using Callback=void (UNITY_INTERFACE_API*)(int);
extern "C" __declspec(dllexport) Callback InitClock12() { return api ? Mark : nullptr; }
extern "C" __declspec(dllexport) int ReadClock12(int i, UINT64* out) {
    if (!complete || i<0 || i>=Count/3 || !out) return 0;
    memcpy(out,ticks+3*i,sizeof(UINT64)*3);
    out[3]=frequency.load();
    return 1;
}
