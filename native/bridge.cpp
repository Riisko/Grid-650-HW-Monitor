// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

#include "SDK/ADLXHelper/Windows/Cpp/ADLXHelper.h"
#include "SDK/Include/IPerformanceMonitoring.h"
#include <cmath>
#include <cstring>
using namespace adlx;
static ADLXHelper helper;
static IADLXGPUPtr gpu;
static IADLXPerformanceMonitoringServicesPtr perf;
static bool initialized = false;
extern "C" __declspec(dllexport) void gm_close() {
    perf = nullptr; gpu = nullptr;
    if (initialized) { helper.Terminate(); initialized = false; }
}
extern "C" __declspec(dllexport) int gm_init() {
    gm_close();
    if (ADLX_FAILED(helper.Initialize())) return 1;
    initialized = true;
    IADLXGPUListPtr list;
    if (ADLX_FAILED(helper.GetSystemServices()->GetGPUs(&list)) || !list) return 2;
    bool bestDiscrete=false; adlx_uint bestMemory=0;
    for (auto i=list->Begin(); i!=list->End(); ++i) {
        IADLXGPUPtr candidate;
        if (ADLX_FAILED(list->At(i,&candidate)) || !candidate) continue;
        ADLX_GPU_TYPE type{}; adlx_uint memory=0;
        bool discrete=ADLX_SUCCEEDED(candidate->Type(&type)) && type==GPUTYPE_DISCRETE;
        if (ADLX_FAILED(candidate->TotalVRAM(&memory))) memory=0;
        if (!gpu || (discrete && !bestDiscrete) || (discrete==bestDiscrete && memory>bestMemory)) {
            gpu=candidate; bestDiscrete=discrete; bestMemory=memory;
        }
    }
    if (!gpu) return 3;
    if (ADLX_FAILED(helper.GetSystemServices()->GetPerformanceMonitoringServices(&perf)) || !perf) return 4;
    return 0;
}
// Copy the name into caller-owned storage; capacity is reported by ADLX in MB.
extern "C" __declspec(dllexport) int gm_info(char* name, int capacity, double* memoryMB) {
    if (!gpu || !name || capacity<1 || !memoryMB) return 1;
    name[0]='\0'; *memoryMB=NAN;
    const char* model=nullptr; adlx_uint total=0;
    if (ADLX_SUCCEEDED(gpu->Name(&model)) && model) {
        std::strncpy(name,model,capacity-1); name[capacity-1]='\0';
    }
    if (ADLX_SUCCEEDED(gpu->TotalVRAM(&total)) && total>0) *memoryMB=total;
    return 0;
}
extern "C" __declspec(dllexport) int gm_read(double* v, int count) {
    if (count < 8 || !gpu || !perf) return 1;
    for(int i=0;i<count;++i) v[i]=NAN;
    IADLXGPUMetricsPtr m;
    if (ADLX_FAILED(perf->GetCurrentGPUMetrics(gpu,&m)) || !m) return 2;
    adlx_double d; adlx_int n;
    if (ADLX_SUCCEEDED(m->GPUUsage(&d))) v[0]=d;
    if (ADLX_SUCCEEDED(m->GPUTemperature(&d))) v[1]=d;
    if (ADLX_SUCCEEDED(m->GPUHotspotTemperature(&d))) v[2]=d;
    if (ADLX_SUCCEEDED(m->GPUVRAM(&n))) v[3]=n;
    if (ADLX_SUCCEEDED(m->GPUClockSpeed(&n))) v[4]=n;
    if (ADLX_SUCCEEDED(m->GPUPower(&d))) v[5]=d;
    if (ADLX_SUCCEEDED(m->GPUFanSpeed(&n))) v[6]=n;
    if (ADLX_SUCCEEDED(m->GPUTotalBoardPower(&d))) v[7]=d;
    return 0;
}
