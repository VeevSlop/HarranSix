/* Harran Six. An independent, host-side DLCoop loader add-on for Steam
   24076292. Only the ordinary CrowdSpawner gameplay interface is used.
   No writes to game binaries, assets, saves, guest processes or network data. */
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>
#include <stdlib.h>
#include "Population.h"

enum { MAX_ZONES = 2048, SPAWNER = 0x98, EXCLUDED = 0xd6,
       CROWD_ENABLED = 0x1429658, ORIGINAL = 0x84900, CHECK_POSITIONS = 0x1f9b87,
       GAME = 0x1c16348, IGAME = 0x1c11a88, HUMANS = 0x443770 };
static Zone zones[MAX_ZONES];
static int nZones, step;
static unsigned char *game;
static HANDLE logFile = INVALID_HANDLE_VALUE;
typedef unsigned char (*Enabled)(void *);
static Enabled original;
static int (*countHumans)(void *, int);
static void *(*getLevel)(void *);
static const char *(*levelName)(void *);
static int (*objectId)(void *);
static unsigned short (*localId)(void *);
static unsigned (*netId)(void *, unsigned short);
static unsigned (*masterId)(void *);
static unsigned char (*validId)(void *, unsigned);
static unsigned char (*authority)(void *);
static Roster roster;
static unsigned long long nextSample, nextLog;
static int checked, eligible, added, restored, lastHumans = -1, lastHost = -1;
static char lastMap;
static void *lastLevel;
static volatile LONG busy;

static void note(const char *s) {
    if (logFile != INVALID_HANDLE_VALUE) {
        DWORD wrote;
        WriteFile(logFile, s, (DWORD)strlen(s), &wrote, NULL);
    }
}
static int getEnv(const wchar_t *key, wchar_t *value, DWORD size) {
    DWORD len = GetEnvironmentVariableW(key, value, size);
    return len && len < size;
}
static int readZones(void) {
    wchar_t path[1024];
    if (!getEnv(L"H6_ZONES", path, 1024)) return 0;
    HANDLE f = CreateFileW(path, GENERIC_READ, FILE_SHARE_READ, NULL, OPEN_EXISTING, 0, NULL);
    if (f == INVALID_HANDLE_VALUE) return 0;
    static char buf[32768];
    DWORD bytes = 0;
    int ok = ReadFile(f, buf, sizeof(buf)-1, &bytes, NULL);
    CloseHandle(f);
    if (!ok || bytes < 8 || bytes == sizeof(buf)-1) return 0;
    buf[bytes] = 0;
    char *p = buf;
    while (*p && nZones < MAX_ZONES) {
        if ((*p != 'S' && *p != 'T') || p[1] != ' ') return 0;
        char *end;
        long v = strtol(p+2, &end, 10);
        if (!v || *end != '\n') return 0;
        zones[nZones].map = *p;
        zones[nZones].id = (int32_t)v;
        ++nZones;
        p = end+1;
    }
    if (p != buf+bytes || nZones != 381) return 0;
    for (int i=0; i<nZones; ++i) {
        if (zones[i].map != (i < 164 ? 'S' : 'T')) return 0;
        if (i && i != 164 && zones[i].id <= zones[i-1].id) return 0;
    }
    return 1;
}

static Zone *lookup(char map, int32_t id) {
    // Cache hits for consecutive positions in the same crowd.
    static Zone *recent;
    if (recent && recent->id == id && recent->map == map) return recent;
    int lo = 0, hi = nZones;
    while (lo < hi) {
        int i = lo + (hi-lo)/2;
        if (zones[i].id == id && zones[i].map == map) return recent = &zones[i];
        if (zones[i].map < map || (zones[i].map == map && zones[i].id < id)) lo = i+1;
        else hi = i;
    }
    return NULL;
}
static char campaign(const char *name) {
    if (!name) return 0;
    const char *base = name;
    for (const char *p=name; *p; ++p) if (*p=='/' || *p=='\\') base = p+1;
    if (!_stricmp(base,"slums") || !_stricmp(base,"slums.exp")) return 'S';
    if (!_stricmp(base,"old_town") || !_stricmp(base,"old_town.exp")) return 'T';
    return 0;
}
static void sample(void *level, unsigned long long now) {
    if (lastLevel != level || (nextSample && now > nextSample+10000)) {
        lastLevel = level;
        memset(&roster,0,sizeof(roster));
        nextSample = nextLog = 0;
    }
    if (now < nextSample) return;
    nextSample = now + 500;
    char map = campaign(levelName(level));
    void *world = *(void **)(game+GAME);
    void *igame = *(void **)(game+IGAME);
    int host = 0, people = 0;
    if (map && world && igame) {
        people = countHumans(world,0); // native human-only roster, not relay connections
        if (people >= 2 && people <= 6) {
            unsigned short id = localId(igame);
            unsigned master = masterId(igame);
            host = id != 0xffff && master != 0xffffffffu &&
                validId(igame,master) && netId(igame,id) == master;
        }
    }
    int prior = roster.accepted;
    observe(&roster,host,people,now);
    if (now >= nextLog || people != lastHumans || host != lastHost ||
        prior != roster.accepted || map != lastMap) {
        char line[256];
        snprintf(line,sizeof(line),"map=%c host=%d humans=%d active=%d target=%d checked=%d eligible=%d enabled=%d restored=%d\n",
            map ? map : '-', host, people, roster.accepted,
            roster.accepted > 4 ? (roster.accepted-4)*step : 0,checked,eligible,added,restored);
        note(line);
        nextLog = now + 15000;
    }
    lastHumans=people; lastHost=host; lastMap=map;
}
static void visit(unsigned char *box) {
    unsigned char *level = (unsigned char *)getLevel(box);
    if (!level) return;
    ++checked;
    sample(level,GetTickCount64());
    if (!lastMap) return;
    Zone *z = lookup(lastMap,objectId(box));
    if (!z) return;
    ++eligible;
    // The game's dynamic mask uses the map fill plus its runtime adjustment.
    // Honour the native placement, height, safe area and distance checks.
    unsigned char *manager = *(unsigned char **)(level+0x9e0);
    int want = 0;
    if (manager && roster.accepted > 4 && authority(box) &&
        !box[0xd4] && !box[0xda]) {
        int base = *(int *)(manager+0x568), delta = *(int *)(manager+0x56c);
        if (base == (lastMap == 'S' ? 12 : 10) && delta >= -15 && delta <= 15)
            want = extra_density(z->id,base+delta,roster.accepted,step);
    }
    int change = apply_zone(z,box,box+EXCLUDED,want);
    if ((change > 0 && !added) || (change < 0 && !restored)) nextLog = 0;
    added += change > 0; restored += change < 0;
}
static unsigned char enabled(void *spawner) {
    unsigned char result = original(spawner);
    if (result && __builtin_return_address(0) == game+CHECK_POSITIONS &&
        InterlockedCompareExchange(&busy,1,0)==0) {
        visit((unsigned char *)spawner-SPAWNER);
        InterlockedExchange(&busy,0);
    }
    return result;
}
static int setup(void) {
    wchar_t option[1024];
    if (!getEnv(L"H6_HOST", option, 1024) || wcscmp(option,L"yes")) return 0;
    if (!getEnv(L"H6_LOG", option, 1024)) return 0;
    logFile = CreateFileW(option, FILE_APPEND_DATA, FILE_SHARE_READ|FILE_SHARE_WRITE, NULL,
                          OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, NULL);
    if (logFile == INVALID_HANDLE_VALUE) return 0;
    if (!getEnv(L"H6_STEP",option,1024) || (step = _wtoi(option)) < 1 || step > 30 || !readZones()) return 0;
    game = (unsigned char *)GetModuleHandleW(L"gamedll_x64_rwdi.dll");
    HMODULE engine = GetModuleHandleW(L"engine_x64_rwdi.dll");
    if (!game || !engine || !GetModuleHandleW(L"coop6.dll")) return 0;
    // Require the exact reviewed gameplay interface in addition to the launcher's build pins.
    if (memcmp(game+0x1f9b84,"\xff\x50\x50\x84\xc0",5) ||
        memcmp(game+0x1f9baa,"\x80\xbd\xd6\x00\x00\x00\x00",7) ||
        memcmp(game+0x1f5300,"\x41\x89\x87\x68\x05\x00\x00",7) ||
        memcmp(game+HUMANS,"\x48\x89\x5c\x24\x08\x57",6) ||
        memcmp(game+0x1cce4e,"\x48\x8b\x0d\xf3\x94\xa4\x01",7) ||
        memcmp(game+0x4a6958,"\x48\x8b\x0d\x29\xb1\x76\x01",7)) return 0;
#define RESOLVE(var,symbol) do { var = (void *)GetProcAddress(engine,symbol); if (!var) return 0; } while(0)
    RESOLVE(getLevel,"?GetLevel@IGSObject@@QEBAPEAVILevel@@XZ");
    RESOLVE(levelName,"?GetLevelName@ILevel@@QEAAPEBDXZ");
    RESOLVE(objectId,"?GetID@IGSObject@@QEBAHXZ");
    RESOLVE(authority,"?ReplIsAuthoritative@IGSObject@@QEBA_NXZ");
    RESOLVE(localId,"?ReplGetLocalId@IGame@@QEBAGXZ");
    RESOLVE(netId,"?ReplGetNetworkId@IGame@@QEBAIG@Z");
    RESOLVE(masterId,"?LobbyGetMasterNetId@IGame@@QEAAIXZ");
    RESOLVE(validId,"?LobbyIsNetworkIdValid@IGame@@QEAA_NI@Z");
    countHumans = (void *)(game + HUMANS);
    // Register only on the ordinary CrowdSpawner secondary gameplay interface.
    // Challenge, boss, encounter, quest wave and other spawn classes retain their handlers.
    Enabled *slot = (Enabled *)(game + CROWD_ENABLED);
    original = (Enabled)(game + ORIGINAL);
    if (*slot != original) return 0;
    DWORD previous, ignored;
    if (!VirtualProtect(slot,sizeof(*slot),PAGE_READWRITE,&previous)) return 0;
    void *was = InterlockedCompareExchangePointer((void *volatile *)slot, (void *)enabled, (void *)original);
    VirtualProtect(slot,sizeof(*slot),previous,&ignored);
    return was == (void *)original;
}
BOOL WINAPI DllMain(HINSTANCE module, DWORD why, LPVOID reserved) {
    (void)module; (void)reserved;
    if (why == DLL_PROCESS_ATTACH) {
        if (setup()) note("READY host population controller\n");
        else note("OFF incompatible game, loader or zone data\n");
    }
    if (why == DLL_PROCESS_DETACH && logFile != INVALID_HANDLE_VALUE) CloseHandle(logFile);
    return TRUE;
}
