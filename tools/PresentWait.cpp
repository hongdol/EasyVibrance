// Offline QPC join for a single Orbit Dash Present. No logger or symbol server required.
#define NOMINMAX
#include <windows.h>
#include <evntrace.h>
#include <evntcons.h>
#include <algorithm>
#include <cerrno>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <cwchar>
#include <initializer_list>

namespace {
using Tick = LONGLONG;
constexpr GUID dxgi = {0xca11c036,0x0102,0x4a2d,{0xa6,0xad,0xf0,0x3c,0xfe,0xd5,0xd3,0xc9}};
constexpr GUID dxg = {0x802ec45a,0x1e99,0x4b83,{0x99,0x20,0x87,0xc9,0x82,0x77,0xba,0x9d}};
constexpr GUID thread = {0x3d6fa8d1,0xfe05,0x11d0,{0x9d,0xda,0x00,0xc0,0x4f,0xd7,0xba,0x7c}};
DWORD pid;
Tick beginTick, returnTick, frequency;
bool invalid;

struct Track {
    DWORD id = 0;
    bool owned = false;
    Tick out = 0, ready = 0, offCpu = 0, runnable = 0, longestReady = 0, unknown = 0;
    unsigned intervals = 0;

    void SwitchOut(Tick t, BYTE state) {
        if (out) invalid = true;
        out = t;
        ready = state == 1 ? t : 0; // Ready at preemption
    }

    void SwitchIn(Tick t) {
        if (out) {
            Tick start = std::max(out, beginTick), stop = std::min(t, returnTick);
            if (stop > start) {
                ++intervals;
                offCpu += stop - start;
                if (ready) {
                    Tick elapsed = std::max<Tick>(0, stop - std::max(ready, start));
                    runnable += elapsed;
                    longestReady = std::max(longestReady, elapsed);
                } else {
                    unknown += stop - start;
                }
            }
        }
        out = ready = 0;
    }

    void Print() const {
        if (!id) { std::printf("null"); return; }
        auto ms = [](Tick t) { return 1000.0 * t / frequency; };
        std::printf("{\"ThreadId\":%lu,\"Intervals\":%u,\"OffCpuMs\":%.6f,"
                    "\"ReadyMs\":%.6f,\"LongestReadyMs\":%.6f,\"BlockedMs\":%.6f,\"UnclassifiedMs\":%.6f}",
                    id, intervals, ms(offCpu), ms(runnable), ms(longestReady),
                    ms(offCpu - runnable - unknown), ms(unknown));
    }
};
Track renderer, submitter;
unsigned starts, stops, submits;
Tick startEvent, stopEvent;
bool ambiguous;

void WINAPI Graphics(EVENT_RECORD *e) {
    const auto &h = e->EventHeader;
    Tick t = h.TimeStamp.QuadPart;
    if (t < beginTick || t > returnTick || h.ProcessId != pid) return;
    auto id = h.EventDescriptor.Id;
    if (h.ProviderId == dxgi) {
        if (id == 42) {
            ++starts;
            renderer.id = h.ThreadId;
            startEvent = t;
        } else if (id == 43) {
            ++stops;
            if (h.ThreadId != renderer.id) invalid = true;
            stopEvent = t;
        }
    } else if (h.ProviderId == dxg && id == 184) {
        if (submits && submitter.id != h.ThreadId) ambiguous = true;
        if (!starts || stops) ambiguous = true;
        ++submits;
        submitter.id = h.ThreadId;
    }
}

void WINAPI Scheduler(EVENT_RECORD *e) {
    const auto &h = e->EventHeader;
    Tick t = h.TimeStamp.QuadPart;
    if (t > returnTick || h.ProviderId != thread) return;
    const auto &d = h.EventDescriptor;
    if (d.Opcode >= 1 && d.Opcode <= 4 && e->UserDataLength >= 8) {
        DWORD owner[2];
        std::memcpy(owner, e->UserData, sizeof(owner));
        for (auto *w : {&renderer, &submitter}) {
            if (w->id && owner[1] == w->id) {
                if (t > beginTick) invalid = true;
                w->owned = (d.Opcode == 1 || d.Opcode == 3) && owner[0] == pid;
                w->out = w->ready = 0;
            }
        }
        return;
    }
    if (d.Opcode != 36 && d.Opcode != 50) return;
    // Windows kernel Thread/CSwitch and Thread/ReadyThread event layouts.
    if (d.Version < 2 || (d.Opcode == 36 ? d.Version > 5 || e->UserDataLength < 16 :
                         d.Version != 2 || e->UserDataLength < 4)) {
        invalid = true;
        return;
    }
    const auto data = static_cast<const BYTE *>(e->UserData);
    DWORD next;
    std::memcpy(&next, data, sizeof(next));
    if (d.Opcode == 50) {
        for (auto *w : {&renderer, &submitter})
            if (w->owned && next == w->id && w->out && !w->ready) w->ready = t;
        return;
    }
    DWORD prev;
    std::memcpy(&prev, data + 4, sizeof(prev));
    // A dispatcher handoff can reselect the same thread without a wait.
    if (prev == next) return;
    for (auto *w : {&renderer, &submitter}) {
        if (!w->owned) continue;
        if (next == w->id) w->SwitchIn(t);
        if (prev == w->id) w->SwitchOut(t, data[14]);
    }
}

bool Read(wchar_t *path, PEVENT_RECORD_CALLBACK consume) {
    EVENT_TRACE_LOGFILEW log{};
    log.LogFileName = path;
    log.ProcessTraceMode = PROCESS_TRACE_MODE_EVENT_RECORD | PROCESS_TRACE_MODE_RAW_TIMESTAMP;
    log.EventRecordCallback = consume;
    auto handle = OpenTraceW(&log);
    if (handle == INVALID_PROCESSTRACE_HANDLE) {
        std::fprintf(stderr, "OpenTrace error %lu\n", GetLastError());
        return false;
    }
    const auto &h = log.LogfileHeader;
    bool ok = h.PerfFreq.QuadPart == frequency && (h.ReservedFlags & 3) == 1 &&
              !h.EventsLost && !h.BuffersLost;
    if (ok) ok = ProcessTrace(&handle, 1, nullptr, nullptr) == ERROR_SUCCESS &&
                 !log.EventsLost && !invalid;
    CloseTrace(handle);
    return ok;
}

Tick Number(const wchar_t *s) {
    wchar_t *end;
    errno = 0;
    Tick n = std::wcstoll(s, &end, 10);
    return !errno && n > 0 && !*end ? n : 0;
}
}

int wmain(int argc, wchar_t **argv) {
    if (argc == 7) {
        Tick process = Number(argv[3]);
        if (process <= MAXDWORD) pid = static_cast<DWORD>(process);
        beginTick = Number(argv[4]);
        returnTick = Number(argv[5]);
        frequency = Number(argv[6]);
    }
    if (!pid || !beginTick || returnTick <= beginTick || !frequency) {
        std::fprintf(stderr, "Usage: PresentWait graphics.etl kernel.etl pid startTicks presentReturnTicks frequency\n");
        return 2;
    }
    if (!Read(argv[1], Graphics) || starts != 1 || stops != 1 || !renderer.id ||
        startEvent > stopEvent) {
        std::fprintf(stderr, "Expected one matching DXGI Present. Check PID, QPC, trace coverage and loss.\n");
        return 3;
    }
    // Several packets can be flushed by the same thread inside one call.
    // Identify a unique observed thread, not a one-to-one packet mapping.
    if (ambiguous || submitter.id == renderer.id)
        submitter.id = 0;
    if (!Read(argv[2], Scheduler) || !renderer.owned || renderer.out || !renderer.intervals) {
        std::fprintf(stderr, "No complete renderer wait. Check CSwitch events, QPC and trace loss.\n");
        return 4;
    }
    // The submitter can go back to sleep before Present returns. Its last
    // interval is clipped to the measured Present window.
    if (!submitter.owned) submitter.id = 0;
    if (submitter.out) submitter.SwitchIn(returnTick);
    std::printf("{\"PresentMs\":%.6f,\"Renderer\":", 1000.0*(returnTick-beginTick)/frequency);
    renderer.Print();
    std::printf(",\"SubmitEvents\":%u,\"Submitter\":", submits);
    submitter.Print();
    std::printf("}\n");
    return 0;
}
