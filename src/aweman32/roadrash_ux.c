/*
 * RoadRashUX (AWEMAN32.DLL hook loader for Road Rash 1996 Windows 95 PC)
 * Guaranteed to load from the game folder on Windows 10/11 (unlike winmm.dll which
 * Windows shims can pre-load from System32). Forwards original AWEMAN32 exports to
 * UX\AWEMAN32_orig.dll and installs clean IAT hooks in ROADRASH.EXE:
 *   1. Built-in TinySoundFont MIDI synthesizer + Windows 10/11 MIDI volume bug fix
 *   2. Plug-and-play XInput modern controller support (hot-plug, analog steering/triggers)
 *   3. Portable HKLM->HKCU registry redirection + automatic dynamic Path resolution
 *   4. Language switcher hook (ENU, DEU, ESP, FRA, ITA)
 *   5. Dedicated SAVES\ folder redirection (with OFN_NOCHANGEDIR) + rolling auto-backup
 */

#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <mmsystem.h>
#include <commdlg.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <stdint.h>
#include <math.h>
#include <ctype.h>

#define TSF_IMPLEMENTATION
#include "tsf.h"

/* ============================================================================
 * Original AWEMAN32.DLL forwarding (UX\AWEMAN32_orig.dll)
 * ============================================================================ */
static HMODULE g_origAweMod = NULL;
FARPROC g_orig_AWEManager = NULL;
FARPROC g_orig_AWEGetObject32 = NULL;
FARPROC g_orig_AWESetObject16 = NULL;
FARPROC g_orig_AWEGetObject16 = NULL;
static char g_gameDir[MAX_PATH] = {0};

static void awe_ensure_loaded(void) {
    if (g_origAweMod) return;
    char p[MAX_PATH];
    snprintf(p, sizeof(p), "%s\\UX\\AWEMAN32_orig.dll", g_gameDir);
    g_origAweMod = LoadLibraryA(p);
    if (g_origAweMod) {
        g_orig_AWEManager     = GetProcAddress(g_origAweMod, MAKEINTRESOURCEA(2));
        g_orig_AWEGetObject32 = GetProcAddress(g_origAweMod, MAKEINTRESOURCEA(3));
        g_orig_AWESetObject16 = GetProcAddress(g_origAweMod, MAKEINTRESOURCEA(4));
        g_orig_AWEGetObject16 = GetProcAddress(g_origAweMod, MAKEINTRESOURCEA(5));
    }
}

/* AWEManager(DWORD id, DWORD cmd, LPARAM p1, LPARAM p2) -> returns non-zero error if no AWE32 */
DWORD WINAPI fwd_AWEManager(DWORD id, DWORD cmd, DWORD p1, DWORD p2) {
    awe_ensure_loaded();
    if (g_orig_AWEManager) {
        typedef DWORD (WINAPI *PFN_AWE)(DWORD, DWORD, DWORD, DWORD);
        return ((PFN_AWE)g_orig_AWEManager)(id, cmd, p1, p2);
    }
    return 1; /* No AWE32 hardware present -> cleanly use GM MIDI tracks */
}

__attribute__((naked)) void __cdecl fwd_AWEGetObject32(void) {
    __asm__ __volatile__("jmp *_g_orig_AWEGetObject32");
}
__attribute__((naked)) void __cdecl fwd_AWESetObject16(void) {
    __asm__ __volatile__("jmp *_g_orig_AWESetObject16");
}
__attribute__((naked)) void __cdecl fwd_AWEGetObject16(void) {
    __asm__ __volatile__("jmp *_g_orig_AWEGetObject16");
}

/* ============================================================================
 * Configuration & Global State
 * ============================================================================ */
static int g_isRoadRash = 0;
static char g_savesDir[MAX_PATH] = {0};
static char g_iniPath[MAX_PATH] = {0};
static char g_logPath[MAX_PATH] = {0};

typedef enum {
    MIDI_MODE_SOUNDFONT = 0,
    MIDI_MODE_SYSTEM    = 1,
    MIDI_MODE_PASSTHRU  = 2
} MidiMode;

static int g_cfgPortableReg = 1;
static int g_cfgSavesFolder = 1;
static MidiMode g_cfgMidiMode = MIDI_MODE_SOUNDFONT;
static char g_cfgSoundFont[MAX_PATH] = "AUDIO\\SOUNDFONTS\\GeneralUser_GS.sf2";
static int g_cfgMidiGainPct = 115;
static int g_cfgEnableXInput = 1;
static int g_cfgDeadzonePct = 22;
static int g_cfgXInputModern = 1;
static LCID g_cfgLangOverride = 0;

static void ux_log(const char *fmt, ...) {
    if (!g_logPath[0]) return;
    FILE *f = fopen(g_logPath, "a");
    if (!f) return;
    va_list ap;
    va_start(ap, fmt);
    vfprintf(f, fmt, ap);
    fprintf(f, "\n");
    va_end(ap);
    fclose(f);
}

static int str_ieq(const char *a, const char *b) {
    if (!a || !b) return 0;
    while (*a && *b) {
        if (tolower((unsigned char)*a) != tolower((unsigned char)*b)) return 0;
        a++; b++;
    }
    return *a == 0 && *b == 0;
}

static int str_istartswith(const char *str, const char *prefix) {
    if (!str || !prefix) return 0;
    while (*prefix) {
        if (tolower((unsigned char)*str) != tolower((unsigned char)*prefix)) return 0;
        str++; prefix++;
    }
    return 1;
}

static void load_config(void) {
    char buf[256];
    g_cfgPortableReg  = GetPrivateProfileIntA("Portable", "PortableRegistry", 1, g_iniPath);
    g_cfgSavesFolder  = GetPrivateProfileIntA("Portable", "SavesFolder", 1, g_iniPath);
    g_cfgMidiGainPct  = GetPrivateProfileIntA("Audio", "MidiGainPercent", 115, g_iniPath);
    if (g_cfgMidiGainPct < 10) g_cfgMidiGainPct = 10;
    if (g_cfgMidiGainPct > 300) g_cfgMidiGainPct = 300;

    GetPrivateProfileStringA("Audio", "MidiMode", "soundfont", buf, sizeof(buf), g_iniPath);
    if (str_ieq(buf, "system")) g_cfgMidiMode = MIDI_MODE_SYSTEM;
    else if (str_ieq(buf, "passthrough")) g_cfgMidiMode = MIDI_MODE_PASSTHRU;
    else g_cfgMidiMode = MIDI_MODE_SOUNDFONT;

    GetPrivateProfileStringA("Audio", "SoundFont", "AUDIO\\SOUNDFONTS\\GeneralUser_GS.sf2",
                             g_cfgSoundFont, sizeof(g_cfgSoundFont), g_iniPath);

    g_cfgEnableXInput = GetPrivateProfileIntA("Controller", "EnableXInput", 1, g_iniPath);
    g_cfgDeadzonePct  = GetPrivateProfileIntA("Controller", "DeadzonePercent", 22, g_iniPath);
    if (g_cfgDeadzonePct < 5) g_cfgDeadzonePct = 5;
    if (g_cfgDeadzonePct > 60) g_cfgDeadzonePct = 60;

    GetPrivateProfileStringA("Controller", "XInputPreset", "modern", buf, sizeof(buf), g_iniPath);
    g_cfgXInputModern = str_ieq(buf, "classic") ? 0 : 1;

    GetPrivateProfileStringA("Language", "Override", "auto", buf, sizeof(buf), g_iniPath);
    if (str_ieq(buf, "ENU"))      g_cfgLangOverride = 0x0409;
    else if (str_ieq(buf, "DEU")) g_cfgLangOverride = 0x0407;
    else if (str_ieq(buf, "ESP")) g_cfgLangOverride = 0x0C0A;
    else if (str_ieq(buf, "FRA")) g_cfgLangOverride = 0x040C;
    else if (str_ieq(buf, "ITA")) g_cfgLangOverride = 0x0410;
    else                          g_cfgLangOverride = 0;
}

/* ============================================================================
 * 1. Built-in TinySoundFont MIDI Stream Engine + Volume Bug Fix
 * ============================================================================ */
#define RR_MIDI_HANDLE ((HMIDISTRM)(UINT_PTR)0x52524D49u)
#define MIDI_SAMPLE_RATE 44100
#define MIDI_BLOCK_FRAMES 1024
#define MIDI_NUM_BUFS 4
#define MIDI_QUEUE_CAP 64

#ifndef MEVT_SHORTMSG
#define MEVT_SHORTMSG ((BYTE)0x00)
#endif
#ifndef MEVT_TEMPO
#define MEVT_TEMPO    ((BYTE)0x01)
#endif
#ifndef MEVT_F_LONG
#define MEVT_F_LONG   0x80000000L
#endif
#ifndef MIDIPROP_SET
#define MIDIPROP_SET     0x80000000L
#define MIDIPROP_GET     0x40000000L
#define MIDIPROP_TIMEDIV 0x00000001L
#define MIDIPROP_TEMPO   0x00000002L
#endif

typedef struct {
    DWORD dwDeltaTime;
    DWORD dwStreamID;
    DWORD dwEvent;
} RR_MIDIEVENT;

typedef void (CALLBACK *MIDI_CALLBACK_FN)(HMIDIOUT, UINT, DWORD_PTR, DWORD_PTR, DWORD_PTR);

typedef MMRESULT (WINAPI *PFN_midiStreamOpen)(LPHMIDISTRM, LPUINT, DWORD, DWORD_PTR, DWORD_PTR, DWORD);
typedef MMRESULT (WINAPI *PFN_midiStreamClose)(HMIDISTRM);
typedef MMRESULT (WINAPI *PFN_midiStreamOut)(HMIDISTRM, LPMIDIHDR, UINT);
typedef MMRESULT (WINAPI *PFN_midiStreamPause)(HMIDISTRM);
typedef MMRESULT (WINAPI *PFN_midiStreamRestart)(HMIDISTRM);
typedef MMRESULT (WINAPI *PFN_midiStreamProperty)(HMIDISTRM, LPBYTE, DWORD);
typedef MMRESULT (WINAPI *PFN_midiOutPrepareHeader)(HMIDIOUT, LPMIDIHDR, UINT);
typedef MMRESULT (WINAPI *PFN_midiOutUnprepareHeader)(HMIDIOUT, LPMIDIHDR, UINT);
typedef MMRESULT (WINAPI *PFN_midiOutReset)(HMIDIOUT);
typedef MMRESULT (WINAPI *PFN_midiOutSetVolume)(HMIDIOUT, DWORD);

static PFN_midiStreamOpen         g_orig_midiStreamOpen = NULL;
static PFN_midiStreamClose        g_orig_midiStreamClose = NULL;
static PFN_midiStreamOut          g_orig_midiStreamOut = NULL;
static PFN_midiStreamPause        g_orig_midiStreamPause = NULL;
static PFN_midiStreamRestart      g_orig_midiStreamRestart = NULL;
static PFN_midiStreamProperty     g_orig_midiStreamProperty = NULL;
static PFN_midiOutPrepareHeader   g_orig_midiOutPrepareHeader = NULL;
static PFN_midiOutUnprepareHeader g_orig_midiOutUnprepareHeader = NULL;
static PFN_midiOutReset           g_orig_midiOutReset = NULL;
static PFN_midiOutSetVolume       g_orig_midiOutSetVolume = NULL;

static CRITICAL_SECTION g_midiCS;
static volatile float g_midiVolL = 1.0f;
static volatile float g_midiVolR = 1.0f;

static tsf *g_tsf = NULL;
static int g_midiOpen = 0;
static volatile int g_midiPlaying = 0;
static volatile int g_midiStopThread = 0;
static HANDLE g_midiThread = NULL;
static HANDLE g_waveEvent = NULL;
static HWAVEOUT g_waveOut = NULL;
static WAVEHDR g_waveHdrs[MIDI_NUM_BUFS];
static int16_t g_waveBufs[MIDI_NUM_BUFS][MIDI_BLOCK_FRAMES * 2];

static DWORD_PTR g_midiCallback = 0;
static DWORD_PTR g_midiInstance = 0;
static DWORD g_midiOpenFlags = 0;

static DWORD g_timeDiv = 480;
static DWORD g_tempoUs = 500000;
static double g_samplesPerTick = 44100.0 * 0.5 / 480.0;

static LPMIDIHDR g_midiQueue[MIDI_QUEUE_CAP];
static int g_qHead = 0;
static int g_qTail = 0;
static int g_qCount = 0;
static DWORD g_curOffset = 0;
static int g_hasEvent = 0;
static RR_MIDIEVENT g_curEv;
static double g_samplesUntilEv = 0.0;

static void midi_update_rate(void) {
    DWORD td = g_timeDiv ? g_timeDiv : 480;
    DWORD tu = g_tempoUs ? g_tempoUs : 500000;
    g_samplesPerTick = ((double)MIDI_SAMPLE_RATE * ((double)tu / 1000000.0)) / (double)td;
}

static void midi_notify_cb(UINT msg, DWORD_PTR p1, DWORD_PTR p2) {
    DWORD cbType = g_midiOpenFlags & CALLBACK_TYPEMASK;
    if (cbType == CALLBACK_FUNCTION && g_midiCallback) {
        MIDI_CALLBACK_FN fn = (MIDI_CALLBACK_FN)g_midiCallback;
        fn((HMIDIOUT)RR_MIDI_HANDLE, msg, g_midiInstance, p1, p2);
    } else if (cbType == CALLBACK_WINDOW && g_midiCallback) {
        PostMessageA((HWND)g_midiCallback, msg, (WPARAM)RR_MIDI_HANDLE, (LPARAM)p1);
    } else if (cbType == CALLBACK_EVENT && g_midiCallback) {
        SetEvent((HANDLE)g_midiCallback);
    }
    (void)p2;
}

static void midi_dispatch_event(const RR_MIDIEVENT *ev) {
    if (!g_tsf) return;
    if (ev->dwEvent & MEVT_F_LONG) return;
    BYTE evType = (BYTE)((ev->dwEvent >> 24) & 0x7F);
    DWORD param = ev->dwEvent & 0x00FFFFFFu;

    if (evType == MEVT_SHORTMSG) {
        BYTE status = (BYTE)(param & 0xFF);
        BYTE d1     = (BYTE)((param >> 8) & 0xFF);
        BYTE d2     = (BYTE)((param >> 16) & 0xFF);
        BYTE cmd    = status & 0xF0;
        int  ch     = status & 0x0F;

        switch (cmd) {
            case 0x80:
                tsf_channel_note_off(g_tsf, ch, d1);
                break;
            case 0x90:
                if (d2 > 0)
                    tsf_channel_note_on(g_tsf, ch, d1, (float)d2 / 127.0f);
                else
                    tsf_channel_note_off(g_tsf, ch, d1);
                break;
            case 0xB0:
                tsf_channel_midi_control(g_tsf, ch, d1, d2);
                break;
            case 0xC0:
                tsf_channel_set_presetnumber(g_tsf, ch, d1, (ch == 9) ? 1 : 0);
                break;
            case 0xE0:
                tsf_channel_set_pitchwheel(g_tsf, ch, (int)(d1 | (d2 << 7)));
                break;
            default:
                break;
        }
    } else if (evType == MEVT_TEMPO) {
        if (param > 0) {
            g_tempoUs = param;
            midi_update_rate();
        }
    }
}

static void midi_render_block(int16_t *outStereo, int numFrames) {
    static float fbuf[MIDI_BLOCK_FRAMES * 2];
    LPMIDIHDR doneList[MIDI_QUEUE_CAP];
    int doneCount = 0;

    EnterCriticalSection(&g_midiCS);
    if (!g_tsf || !g_midiPlaying) {
        LeaveCriticalSection(&g_midiCS);
        memset(outStereo, 0, (size_t)numFrames * 2 * sizeof(int16_t));
        return;
    }

    int pos = 0;
    while (pos < numFrames) {
        if (!g_hasEvent) {
            while (g_qCount > 0) {
                LPMIDIHDR cur = g_midiQueue[g_qHead];
                if (g_curOffset + 12 <= cur->dwBytesRecorded) break;
                g_qHead = (g_qHead + 1) % MIDI_QUEUE_CAP;
                g_qCount--;
                g_curOffset = 0;
                cur->dwFlags = (cur->dwFlags & ~MHDR_INQUEUE) | MHDR_DONE;
                if (doneCount < MIDI_QUEUE_CAP) doneList[doneCount++] = cur;
            }

            if (g_qCount == 0) {
                int rem = numFrames - pos;
                tsf_render_float(g_tsf, fbuf + pos * 2, rem, 0);
                pos = numFrames;
                break;
            }

            LPMIDIHDR cur = g_midiQueue[g_qHead];
            memcpy(&g_curEv, cur->lpData + g_curOffset, 12);
            g_curOffset += 12;
            if (g_curEv.dwEvent & MEVT_F_LONG) {
                DWORD len = g_curEv.dwEvent & 0x00FFFFFFu;
                DWORD pad = (len + 3u) & ~3u;
                g_curOffset += pad;
            }
            g_samplesUntilEv += (double)g_curEv.dwDeltaTime * g_samplesPerTick;
            g_hasEvent = 1;
        }

        if (g_hasEvent) {
            int toRender = (int)g_samplesUntilEv;
            if (toRender > (numFrames - pos)) toRender = numFrames - pos;
            if (toRender > 0) {
                tsf_render_float(g_tsf, fbuf + pos * 2, toRender, 0);
                pos += toRender;
                g_samplesUntilEv -= (double)toRender;
            }
            if (g_samplesUntilEv < 1.0) {
                midi_dispatch_event(&g_curEv);
                g_hasEvent = 0;
            }
        }
    }
    LeaveCriticalSection(&g_midiCS);

    for (int i = 0; i < doneCount; i++) {
        midi_notify_cb(MOM_DONE, (DWORD_PTR)doneList[i], 0);
    }

    float gain = (float)g_cfgMidiGainPct / 100.0f;
    float volL = g_midiVolL * gain;
    float volR = g_midiVolR * gain;
    for (int i = 0; i < numFrames; i++) {
        float l = fbuf[i * 2 + 0] * volL;
        float r = fbuf[i * 2 + 1] * volR;
        if (l > 0.9f || l < -0.9f) l = tanhf(l);
        if (r > 0.9f || r < -0.9f) r = tanhf(r);
        if (l > 1.0f) l = 1.0f; else if (l < -1.0f) l = -1.0f;
        if (r > 1.0f) r = 1.0f; else if (r < -1.0f) r = -1.0f;
        outStereo[i * 2 + 0] = (int16_t)(l * 32767.0f);
        outStereo[i * 2 + 1] = (int16_t)(r * 32767.0f);
    }
}

static DWORD WINAPI midi_audio_thread(LPVOID param) {
    (void)param;
    while (!g_midiStopThread) {
        int submitted = 0;
        for (int i = 0; i < MIDI_NUM_BUFS; i++) {
            if (g_midiStopThread) break;
            if ((g_waveHdrs[i].dwFlags & WHDR_INQUEUE) == 0) {
                midi_render_block(g_waveBufs[i], MIDI_BLOCK_FRAMES);
                waveOutWrite(g_waveOut, &g_waveHdrs[i], sizeof(WAVEHDR));
                submitted++;
            }
        }
        if (!submitted && !g_midiStopThread) {
            WaitForSingleObject(g_waveEvent, 10);
        }
    }
    return 0;
}

static int midi_open_soundfont(void) {
    char sfFull[MAX_PATH];
    if (g_cfgSoundFont[1] == ':' || g_cfgSoundFont[0] == '\\') {
        lstrcpynA(sfFull, g_cfgSoundFont, MAX_PATH);
    } else {
        snprintf(sfFull, sizeof(sfFull), "%s\\%s", g_gameDir, g_cfgSoundFont);
    }

    g_tsf = tsf_load_filename(sfFull);
    if (!g_tsf) {
        ux_log("[Audio] Failed to load SoundFont '%s' -> falling back to system MIDI", sfFull);
        return 0;
    }

    tsf_set_output(g_tsf, TSF_STEREO_INTERLEAVED, MIDI_SAMPLE_RATE, -6.0f);
    tsf_set_max_voices(g_tsf, 96);
    tsf_channel_set_bank_preset(g_tsf, 9, 128, 0);

    g_waveEvent = CreateEventA(NULL, FALSE, FALSE, NULL);
    WAVEFORMATEX wfx;
    memset(&wfx, 0, sizeof(wfx));
    wfx.wFormatTag      = WAVE_FORMAT_PCM;
    wfx.nChannels       = 2;
    wfx.nSamplesPerSec  = MIDI_SAMPLE_RATE;
    wfx.wBitsPerSample  = 16;
    wfx.nBlockAlign     = 4;
    wfx.nAvgBytesPerSec = MIDI_SAMPLE_RATE * 4;

    MMRESULT mr = waveOutOpen(&g_waveOut, WAVE_MAPPER, &wfx, (DWORD_PTR)g_waveEvent, 0, CALLBACK_EVENT);
    if (mr != MMSYSERR_NOERROR) {
        ux_log("[Audio] waveOutOpen failed (%u) -> falling back to system MIDI", (unsigned)mr);
        CloseHandle(g_waveEvent); g_waveEvent = NULL;
        tsf_close(g_tsf); g_tsf = NULL;
        return 0;
    }

    for (int i = 0; i < MIDI_NUM_BUFS; i++) {
        memset(&g_waveHdrs[i], 0, sizeof(WAVEHDR));
        memset(g_waveBufs[i], 0, sizeof(g_waveBufs[i]));
        g_waveHdrs[i].lpData = (LPSTR)g_waveBufs[i];
        g_waveHdrs[i].dwBufferLength = sizeof(g_waveBufs[i]);
        waveOutPrepareHeader(g_waveOut, &g_waveHdrs[i], sizeof(WAVEHDR));
    }

    g_qHead = g_qTail = g_qCount = 0;
    g_curOffset = 0;
    g_hasEvent = 0;
    g_samplesUntilEv = 0.0;
    g_timeDiv = 480;
    g_tempoUs = 500000;
    midi_update_rate();
    g_midiPlaying = 0;
    g_midiStopThread = 0;
    g_midiOpen = 1;

    g_midiThread = CreateThread(NULL, 0, midi_audio_thread, NULL, 0, NULL);
    if (g_midiThread) SetThreadPriority(g_midiThread, THREAD_PRIORITY_ABOVE_NORMAL);

    ux_log("[Audio] TinySoundFont engine active: '%s' (%d Hz, gain=%d%%)",
           sfFull, MIDI_SAMPLE_RATE, g_cfgMidiGainPct);
    return 1;
}

static MMRESULT WINAPI hk_midiStreamOpen(LPHMIDISTRM lphStream, LPUINT puDeviceID, DWORD cMidi,
                                         DWORD_PTR dwCallback, DWORD_PTR dwInstance, DWORD fdwOpen) {
    if (g_cfgMidiMode == MIDI_MODE_SOUNDFONT && !g_midiOpen) {
        g_midiCallback  = dwCallback;
        g_midiInstance  = dwInstance;
        g_midiOpenFlags = fdwOpen;
        if (midi_open_soundfont()) {
            if (lphStream) *lphStream = RR_MIDI_HANDLE;
            midi_notify_cb(MOM_OPEN, 0, 0);
            return MMSYSERR_NOERROR;
        }
    }
    return g_orig_midiStreamOpen(lphStream, puDeviceID, cMidi, dwCallback, dwInstance, fdwOpen);
}

static MMRESULT WINAPI hk_midiStreamProperty(HMIDISTRM hms, LPBYTE lppropdata, DWORD dwProperty) {
    if (hms == RR_MIDI_HANDLE && g_midiOpen) {
        if (!lppropdata) return MMSYSERR_INVALPARAM;
        EnterCriticalSection(&g_midiCS);
        if (dwProperty & MIDIPROP_TIMEDIV) {
            MIDIPROPTIMEDIV *p = (MIDIPROPTIMEDIV *)lppropdata;
            if (dwProperty & MIDIPROP_SET) {
                g_timeDiv = p->dwTimeDiv & 0x7FFFu;
                midi_update_rate();
            } else if (dwProperty & MIDIPROP_GET) {
                p->dwTimeDiv = g_timeDiv;
            }
        } else if (dwProperty & MIDIPROP_TEMPO) {
            MIDIPROPTEMPO *p = (MIDIPROPTEMPO *)lppropdata;
            if (dwProperty & MIDIPROP_SET) {
                g_tempoUs = p->dwTempo;
                midi_update_rate();
            } else if (dwProperty & MIDIPROP_GET) {
                p->dwTempo = g_tempoUs;
            }
        }
        LeaveCriticalSection(&g_midiCS);
        return MMSYSERR_NOERROR;
    }
    return g_orig_midiStreamProperty(hms, lppropdata, dwProperty);
}

static MMRESULT WINAPI hk_midiOutPrepareHeader(HMIDIOUT hmo, LPMIDIHDR lpMidiOutHdr, UINT cbMidiOutHdr) {
    if ((HMIDISTRM)hmo == RR_MIDI_HANDLE && g_midiOpen) {
        if (!lpMidiOutHdr) return MMSYSERR_INVALPARAM;
        lpMidiOutHdr->dwFlags |= MHDR_PREPARED;
        lpMidiOutHdr->dwFlags &= ~(MHDR_DONE | MHDR_INQUEUE);
        return MMSYSERR_NOERROR;
    }
    return g_orig_midiOutPrepareHeader(hmo, lpMidiOutHdr, cbMidiOutHdr);
}

static MMRESULT WINAPI hk_midiOutUnprepareHeader(HMIDIOUT hmo, LPMIDIHDR lpMidiOutHdr, UINT cbMidiOutHdr) {
    if ((HMIDISTRM)hmo == RR_MIDI_HANDLE && g_midiOpen) {
        if (!lpMidiOutHdr) return MMSYSERR_INVALPARAM;
        lpMidiOutHdr->dwFlags &= ~MHDR_PREPARED;
        return MMSYSERR_NOERROR;
    }
    return g_orig_midiOutUnprepareHeader(hmo, lpMidiOutHdr, cbMidiOutHdr);
}

static MMRESULT WINAPI hk_midiStreamOut(HMIDISTRM hms, LPMIDIHDR lpMidiHdr, UINT cbMidiHdr) {
    if (hms == RR_MIDI_HANDLE && g_midiOpen) {
        if (!lpMidiHdr) return MMSYSERR_INVALPARAM;
        EnterCriticalSection(&g_midiCS);
        if (g_qCount >= MIDI_QUEUE_CAP) {
            LeaveCriticalSection(&g_midiCS);
            return MIDIERR_STILLPLAYING;
        }
        lpMidiHdr->dwFlags = (lpMidiHdr->dwFlags & ~MHDR_DONE) | MHDR_INQUEUE;
        g_midiQueue[g_qTail] = lpMidiHdr;
        g_qTail = (g_qTail + 1) % MIDI_QUEUE_CAP;
        g_qCount++;
        LeaveCriticalSection(&g_midiCS);
        return MMSYSERR_NOERROR;
    }
    return g_orig_midiStreamOut(hms, lpMidiHdr, cbMidiHdr);
}

static MMRESULT WINAPI hk_midiStreamRestart(HMIDISTRM hms) {
    if (hms == RR_MIDI_HANDLE && g_midiOpen) {
        EnterCriticalSection(&g_midiCS);
        g_midiPlaying = 1;
        LeaveCriticalSection(&g_midiCS);
        return MMSYSERR_NOERROR;
    }
    return g_orig_midiStreamRestart(hms);
}

static MMRESULT WINAPI hk_midiStreamPause(HMIDISTRM hms) {
    if (hms == RR_MIDI_HANDLE && g_midiOpen) {
        EnterCriticalSection(&g_midiCS);
        g_midiPlaying = 0;
        if (g_tsf) tsf_note_off_all(g_tsf);
        LeaveCriticalSection(&g_midiCS);
        return MMSYSERR_NOERROR;
    }
    return g_orig_midiStreamPause(hms);
}

static MMRESULT WINAPI hk_midiOutReset(HMIDIOUT hmo) {
    if ((HMIDISTRM)hmo == RR_MIDI_HANDLE && g_midiOpen) {
        LPMIDIHDR flushed[MIDI_QUEUE_CAP];
        int nFlushed = 0;

        EnterCriticalSection(&g_midiCS);
        g_midiPlaying = 0;
        g_hasEvent = 0;
        g_curOffset = 0;
        g_samplesUntilEv = 0.0;
        if (g_tsf) {
            tsf_reset(g_tsf);
            tsf_channel_set_bank_preset(g_tsf, 9, 128, 0);
        }
        while (g_qCount > 0) {
            LPMIDIHDR h = g_midiQueue[g_qHead];
            g_qHead = (g_qHead + 1) % MIDI_QUEUE_CAP;
            g_qCount--;
            h->dwFlags = (h->dwFlags & ~MHDR_INQUEUE) | MHDR_DONE;
            if (nFlushed < MIDI_QUEUE_CAP) flushed[nFlushed++] = h;
        }
        LeaveCriticalSection(&g_midiCS);

        for (int i = 0; i < nFlushed; i++) {
            midi_notify_cb(MOM_DONE, (DWORD_PTR)flushed[i], 0);
        }
        return MMSYSERR_NOERROR;
    }
    return g_orig_midiOutReset(hmo);
}

static MMRESULT WINAPI hk_midiStreamClose(HMIDISTRM hms) {
    if (hms == RR_MIDI_HANDLE && g_midiOpen) {
        hk_midiOutReset((HMIDIOUT)hms);
        g_midiStopThread = 1;
        if (g_waveEvent) SetEvent(g_waveEvent);
        if (g_midiThread) {
            WaitForSingleObject(g_midiThread, 2000);
            CloseHandle(g_midiThread);
            g_midiThread = NULL;
        }
        if (g_waveOut) {
            waveOutReset(g_waveOut);
            for (int i = 0; i < MIDI_NUM_BUFS; i++) {
                waveOutUnprepareHeader(g_waveOut, &g_waveHdrs[i], sizeof(WAVEHDR));
            }
            waveOutClose(g_waveOut);
            g_waveOut = NULL;
        }
        if (g_waveEvent) { CloseHandle(g_waveEvent); g_waveEvent = NULL; }
        EnterCriticalSection(&g_midiCS);
        if (g_tsf) { tsf_close(g_tsf); g_tsf = NULL; }
        g_midiOpen = 0;
        LeaveCriticalSection(&g_midiCS);
        midi_notify_cb(MOM_CLOSE, 0, 0);
        return MMSYSERR_NOERROR;
    }
    return g_orig_midiStreamClose(hms);
}

static MMRESULT WINAPI hk_midiOutSetVolume(HMIDIOUT hmo, DWORD dwVolume) {
    if (g_cfgMidiMode != MIDI_MODE_PASSTHRU) {
        WORD volL = (WORD)(dwVolume & 0xFFFFu);
        WORD volR = (WORD)((dwVolume >> 16) & 0xFFFFu);
        g_midiVolL = (float)volL / 65535.0f;
        g_midiVolR = (float)volR / 65535.0f;
        return MMSYSERR_NOERROR;
    }
    return g_orig_midiOutSetVolume(hmo, dwVolume);
}

/* ============================================================================
 * 2. Plug-and-Play XInput Modern Controller Support
 * ============================================================================ */
typedef struct {
    WORD  wButtons;
    BYTE  bLeftTrigger;
    BYTE  bRightTrigger;
    SHORT sThumbLX;
    SHORT sThumbLY;
    SHORT sThumbRX;
    SHORT sThumbRY;
} RR_XINPUT_GAMEPAD;

typedef struct {
    DWORD             dwPacketNumber;
    RR_XINPUT_GAMEPAD Gamepad;
} RR_XINPUT_STATE;

#define RR_XBTN_DPAD_UP    0x0001
#define RR_XBTN_DPAD_DOWN  0x0002
#define RR_XBTN_DPAD_LEFT  0x0004
#define RR_XBTN_DPAD_RIGHT 0x0008
#define RR_XBTN_START      0x0010
#define RR_XBTN_BACK       0x0020
#define RR_XBTN_LTHUMB     0x0040
#define RR_XBTN_RTHUMB     0x0080
#define RR_XBTN_LB         0x0100
#define RR_XBTN_RB         0x0200
#define RR_XBTN_A          0x1000
#define RR_XBTN_B          0x2000
#define RR_XBTN_X          0x4000
#define RR_XBTN_Y          0x8000

typedef DWORD (WINAPI *PFN_XInputGetState)(DWORD, RR_XINPUT_STATE *);
typedef MMRESULT (WINAPI *PFN_joyGetDevCapsA)(UINT_PTR, LPJOYCAPSA, UINT);
typedef MMRESULT (WINAPI *PFN_joyGetPosEx)(UINT, LPJOYINFOEX);
typedef MMRESULT (WINAPI *PFN_joySetCapture)(HWND, UINT, UINT, BOOL);
typedef MMRESULT (WINAPI *PFN_joyReleaseCapture)(UINT);

static PFN_joyGetDevCapsA    g_orig_joyGetDevCapsA = NULL;
static PFN_joyGetPosEx       g_orig_joyGetPosEx = NULL;
static PFN_joySetCapture     g_orig_joySetCapture = NULL;
static PFN_joyReleaseCapture g_orig_joyReleaseCapture = NULL;

static int g_xinputTried = 0;
static PFN_XInputGetState g_fnXInputGetState = NULL;
static int g_xinputActiveSlot = -1;
static DWORD g_xinputLastScan = 0;
static int g_prevStartPressed = 0;

static void xinput_ensure_loaded(void) {
    if (g_xinputTried) return;
    g_xinputTried = 1;
    const char *dlls[] = { "xinput1_4.dll", "xinput1_3.dll", "xinput9_1_0.dll" };
    for (int i = 0; i < 3; i++) {
        HMODULE h = LoadLibraryA(dlls[i]);
        if (h) {
            g_fnXInputGetState = (PFN_XInputGetState)GetProcAddress(h, "XInputGetState");
            if (g_fnXInputGetState) {
                ux_log("[Controller] Loaded %s for plug-and-play XInput (preset=%s, deadzone=%d%%)",
                       dlls[i], g_cfgXInputModern ? "modern" : "classic", g_cfgDeadzonePct);
                return;
            }
        }
    }
    ux_log("[Controller] XInput DLL not found; falling back to legacy WinMM joystick");
}

static int xinput_poll(RR_XINPUT_STATE *outState) {
    xinput_ensure_loaded();
    if (!g_fnXInputGetState) return 0;

    if (g_xinputActiveSlot >= 0) {
        if (g_fnXInputGetState((DWORD)g_xinputActiveSlot, outState) == ERROR_SUCCESS)
            return 1;
        g_xinputActiveSlot = -1;
    }

    DWORD now = GetTickCount();
    if (now - g_xinputLastScan < 500 && g_xinputLastScan != 0) return 0;
    g_xinputLastScan = now;

    for (DWORD i = 0; i < 4; i++) {
        if (g_fnXInputGetState(i, outState) == ERROR_SUCCESS) {
            g_xinputActiveSlot = (int)i;
            ux_log("[Controller] XInput controller connected on slot %u", (unsigned)i);
            return 1;
        }
    }
    return 0;
}

static DWORD scale_axis(int val, int deadzone) {
    if (val > -deadzone && val < deadzone) return 32767u;
    float norm;
    if (val > 0) norm = (float)(val - deadzone) / (float)(32767 - deadzone);
    else         norm = (float)(val + deadzone) / (float)(32768 - deadzone);
    if (norm > 1.0f) norm = 1.0f;
    if (norm < -1.0f) norm = -1.0f;
    int res = (int)(32767.5f + norm * 32767.5f);
    if (res < 0) res = 0;
    if (res > 65535) res = 65535;
    return (DWORD)res;
}

static void xinput_send_pause_key(void) {
    HWND fg = GetForegroundWindow();
    if (!fg) return;
    DWORD pid = 0;
    GetWindowThreadProcessId(fg, &pid);
    if (pid != GetCurrentProcessId()) return;
    PostMessageA(fg, WM_KEYDOWN, 'P', 0x00190001);
    PostMessageA(fg, WM_CHAR,    'p', 0x00190001);
    PostMessageA(fg, WM_KEYUP,   'P', 0xC0190001);
}

static MMRESULT WINAPI hk_joyGetDevCapsA(UINT_PTR uJoyID, LPJOYCAPSA pjc, UINT cbjc) {
    if (g_cfgEnableXInput && uJoyID == 0 && pjc && cbjc >= sizeof(JOYCAPSA)) {
        xinput_ensure_loaded();
        if (g_fnXInputGetState) {
            memset(pjc, 0, cbjc);
            pjc->wMid = 0x045E;
            pjc->wPid = 0x028E;
            lstrcpynA(pjc->szPname, "Road Rash XInput Gamepad", MAXPNAMELEN);
            pjc->wXmin = 0; pjc->wXmax = 65535;
            pjc->wYmin = 0; pjc->wYmax = 65535;
            pjc->wZmin = 0; pjc->wZmax = 65535;
            pjc->wRmin = 0; pjc->wRmax = 65535;
            pjc->wNumButtons = 10;
            pjc->wMaxButtons = 10;
            pjc->wNumAxes = 4;
            pjc->wMaxAxes = 4;
            pjc->wCaps = JOYCAPS_HASZ | JOYCAPS_HASR | JOYCAPS_HASPOV | JOYCAPS_POV4DIR;
            return JOYERR_NOERROR;
        }
    }
    return g_orig_joyGetDevCapsA(uJoyID, pjc, cbjc);
}

static MMRESULT WINAPI hk_joySetCapture(HWND hwnd, UINT uJoyID, UINT uPeriod, BOOL fChanged) {
    if (g_cfgEnableXInput && uJoyID == 0) {
        xinput_ensure_loaded();
        if (g_fnXInputGetState) return JOYERR_NOERROR;
    }
    return g_orig_joySetCapture(hwnd, uJoyID, uPeriod, fChanged);
}

static MMRESULT WINAPI hk_joyReleaseCapture(UINT uJoyID) {
    if (g_cfgEnableXInput && uJoyID == 0) {
        if (g_fnXInputGetState) return JOYERR_NOERROR;
    }
    return g_orig_joyReleaseCapture(uJoyID);
}

static MMRESULT WINAPI hk_joyGetPosEx(UINT uJoyID, LPJOYINFOEX pji) {
    if (g_cfgEnableXInput && uJoyID == 0 && pji) {
        RR_XINPUT_STATE st;
        if (xinput_poll(&st)) {
            int dz = (32767 * g_cfgDeadzonePct) / 100;
            WORD b = st.Gamepad.wButtons;

            DWORD xpos = scale_axis((int)st.Gamepad.sThumbLX, dz);
            if (b & RR_XBTN_DPAD_LEFT)  xpos = 0;
            if (b & RR_XBTN_DPAD_RIGHT) xpos = 65535;

            DWORD ypos = 32767u;
            if (g_cfgXInputModern) {
                int gas   = (st.Gamepad.bRightTrigger > 25) ? st.Gamepad.bRightTrigger : ((b & RR_XBTN_A) ? 255 : 0);
                int brake = (st.Gamepad.bLeftTrigger  > 25) ? st.Gamepad.bLeftTrigger  : ((b & RR_XBTN_B) ? 255 : 0);
                if (brake > 0 && brake >= gas) {
                    ypos = 32767u + (DWORD)((brake * 32768) / 255);
                } else if (gas > 0) {
                    ypos = 32767u - (DWORD)((gas * 32767) / 255);
                }
            } else {
                ypos = scale_axis(-(int)st.Gamepad.sThumbLY, dz);
                if (b & RR_XBTN_A) ypos = 0;
                if (b & RR_XBTN_B) ypos = 65535;
            }

            DWORD rpos = scale_axis((int)st.Gamepad.sThumbRX, dz);
            if (b & RR_XBTN_LTHUMB) rpos = 0;
            if (b & RR_XBTN_RTHUMB) rpos = 65535;

            DWORD btns = 0;
            if (b & RR_XBTN_X)    btns |= (1u << 0);
            if (b & RR_XBTN_Y)    btns |= (1u << 1);
            if (b & RR_XBTN_LB)   btns |= (1u << 2);
            if (b & RR_XBTN_RB)   btns |= (1u << 3);
            if (b & RR_XBTN_BACK) btns |= (1u << 4);
            if (b & RR_XBTN_A)    btns |= (1u << 5);
            if (b & RR_XBTN_B)    btns |= (1u << 6);

            int startNow = (b & RR_XBTN_START) ? 1 : 0;
            if (startNow && !g_prevStartPressed) {
                xinput_send_pause_key();
            }
            g_prevStartPressed = startNow;

            DWORD pov = JOY_POVCENTERED;
            if (b & RR_XBTN_DPAD_UP)         pov = 0;
            else if (b & RR_XBTN_DPAD_RIGHT) pov = 9000;
            else if (b & RR_XBTN_DPAD_DOWN)  pov = 18000;
            else if (b & RR_XBTN_DPAD_LEFT)  pov = 27000;

            pji->dwXpos = xpos;
            pji->dwYpos = ypos;
            pji->dwZpos = 32767u;
            pji->dwRpos = rpos;
            pji->dwUpos = 32767u;
            pji->dwVpos = 32767u;
            pji->dwButtons = btns;
            pji->dwButtonNumber = 0;
            pji->dwPOV = pov;
            return JOYERR_NOERROR;
        }

        MMRESULT mr = g_orig_joyGetPosEx(uJoyID, pji);
        if (mr == JOYERR_NOERROR) return mr;

        pji->dwXpos = 32767u;
        pji->dwYpos = 32767u;
        pji->dwZpos = 32767u;
        pji->dwRpos = 32767u;
        pji->dwUpos = 32767u;
        pji->dwVpos = 32767u;
        pji->dwButtons = 0;
        pji->dwButtonNumber = 0;
        pji->dwPOV = JOY_POVCENTERED;
        return JOYERR_NOERROR;
    }
    return g_orig_joyGetPosEx(uJoyID, pji);
}

/* ============================================================================
 * 3. Portable Registry Redirection + Language Switcher + Saves Folder Hooks
 * ============================================================================ */
#define RR_REG_PREFIX "SOFTWARE\\Electronic Arts\\RoadRash 95"
#define MAX_TRACKED_KEYS 64

static CRITICAL_SECTION g_regCS;
static HKEY g_trackedKeys[MAX_TRACKED_KEYS];
static int g_trackedCount = 0;

static void track_key_add(HKEY h) {
    if (!h) return;
    EnterCriticalSection(&g_regCS);
    for (int i = 0; i < g_trackedCount; i++) {
        if (g_trackedKeys[i] == h) { LeaveCriticalSection(&g_regCS); return; }
    }
    if (g_trackedCount < MAX_TRACKED_KEYS) g_trackedKeys[g_trackedCount++] = h;
    LeaveCriticalSection(&g_regCS);
}

static void track_key_remove(HKEY h) {
    if (!h) return;
    EnterCriticalSection(&g_regCS);
    for (int i = 0; i < g_trackedCount; i++) {
        if (g_trackedKeys[i] == h) {
            g_trackedKeys[i] = g_trackedKeys[--g_trackedCount];
            break;
        }
    }
    LeaveCriticalSection(&g_regCS);
}

static int track_key_contains(HKEY h) {
    if (!h) return 0;
    int found = 0;
    EnterCriticalSection(&g_regCS);
    for (int i = 0; i < g_trackedCount; i++) {
        if (g_trackedKeys[i] == h) { found = 1; break; }
    }
    LeaveCriticalSection(&g_regCS);
    return found;
}

typedef LONG (WINAPI *PFN_RegOpenKeyExA)(HKEY, LPCSTR, DWORD, REGSAM, PHKEY);
typedef LONG (WINAPI *PFN_RegCreateKeyExA)(HKEY, LPCSTR, DWORD, LPSTR, DWORD, REGSAM, LPSECURITY_ATTRIBUTES, PHKEY, LPDWORD);
typedef LONG (WINAPI *PFN_RegQueryValueExA)(HKEY, LPCSTR, LPDWORD, LPDWORD, LPBYTE, LPDWORD);
typedef LONG (WINAPI *PFN_RegSetValueExA)(HKEY, LPCSTR, DWORD, DWORD, const BYTE *, DWORD);
typedef LONG (WINAPI *PFN_RegCloseKey)(HKEY);
typedef LCID (WINAPI *PFN_GetThreadLocale)(void);
typedef BOOL (WINAPI *PFN_GetOpenFileNameA)(LPOPENFILENAMEA);
typedef BOOL (WINAPI *PFN_GetSaveFileNameA)(LPOPENFILENAMEA);

static PFN_RegOpenKeyExA    g_orig_RegOpenKeyExA = NULL;
static PFN_RegCreateKeyExA  g_orig_RegCreateKeyExA = NULL;
static PFN_RegQueryValueExA g_orig_RegQueryValueExA = NULL;
static PFN_RegSetValueExA   g_orig_RegSetValueExA = NULL;
static PFN_RegCloseKey      g_orig_RegCloseKey = NULL;
static PFN_GetThreadLocale  g_orig_GetThreadLocale = NULL;
static PFN_GetOpenFileNameA g_orig_GetOpenFileNameA = NULL;
static PFN_GetSaveFileNameA g_orig_GetSaveFileNameA = NULL;

typedef HHOOK   (WINAPI *PFN_SetWindowsHookExA)(int, HOOKPROC, HINSTANCE, DWORD);
typedef ATOM    (WINAPI *PFN_RegisterClassA)(const WNDCLASSA *);
typedef BOOL    (WINAPI *PFN_PeekMessageA)(LPMSG, HWND, UINT, UINT, UINT);
typedef LRESULT (WINAPI *PFN_DispatchMessageA)(const MSG *);

static PFN_SetWindowsHookExA g_orig_SetWindowsHookExA = NULL;
static PFN_RegisterClassA    g_orig_RegisterClassA = NULL;
static PFN_PeekMessageA      g_orig_PeekMessageA = NULL;
static PFN_DispatchMessageA  g_orig_DispatchMessageA = NULL;
static HHOOK   g_uxKbdHook = NULL;
static HHOOK   g_uxGetMsgHook = NULL;
static HHOOK   g_uxCallWndHook = NULL;
static WNDPROC g_origRashWndProc = NULL;

static void seed_default_hkcu_settings(HKEY hk) {
    BYTE bOne = 1, bZero = 0;
    DWORD vidLarge = 2;
    DWORD sz = 1;
    if (g_orig_RegQueryValueExA(hk, "HiRes", NULL, NULL, NULL, &sz) != ERROR_SUCCESS)
        g_orig_RegSetValueExA(hk, "HiRes", 0, REG_BINARY, &bOne, 1);
    if (g_orig_RegQueryValueExA(hk, "HiResBikers", NULL, NULL, NULL, &sz) != ERROR_SUCCESS)
        g_orig_RegSetValueExA(hk, "HiResBikers", 0, REG_BINARY, &bOne, 1);
    if (g_orig_RegQueryValueExA(hk, "HiResCars", NULL, NULL, NULL, &sz) != ERROR_SUCCESS)
        g_orig_RegSetValueExA(hk, "HiResCars", 0, REG_BINARY, &bOne, 1);
    if (g_orig_RegQueryValueExA(hk, "CheckDialup", NULL, NULL, NULL, &sz) != ERROR_SUCCESS)
        g_orig_RegSetValueExA(hk, "CheckDialup", 0, REG_BINARY, &bZero, 1);
    if (g_orig_RegQueryValueExA(hk, "OpponentList", NULL, NULL, NULL, &sz) != ERROR_SUCCESS)
        g_orig_RegSetValueExA(hk, "OpponentList", 0, REG_BINARY, &bOne, 1);
    if (g_orig_RegQueryValueExA(hk, "MiniDash", NULL, NULL, NULL, &sz) != ERROR_SUCCESS)
        g_orig_RegSetValueExA(hk, "MiniDash", 0, REG_BINARY, &bZero, 1);
    if (g_orig_RegQueryValueExA(hk, "VideoMode", NULL, NULL, NULL, &sz) != ERROR_SUCCESS)
        g_orig_RegSetValueExA(hk, "VideoMode", 0, REG_DWORD, (const BYTE *)&vidLarge, 4);
}

static LONG WINAPI hk_RegOpenKeyExA(HKEY hKey, LPCSTR lpSubKey, DWORD ulOptions, REGSAM samDesired, PHKEY phkResult) {
    int isRR = (lpSubKey && str_istartswith(lpSubKey, RR_REG_PREFIX));
    if (g_cfgPortableReg && isRR && hKey == HKEY_LOCAL_MACHINE) {
        hKey = HKEY_CURRENT_USER;
        LONG r = g_orig_RegOpenKeyExA(hKey, lpSubKey, ulOptions, samDesired, phkResult);
        if (r == ERROR_FILE_NOT_FOUND && str_ieq(lpSubKey, RR_REG_PREFIX)) {
            DWORD disp = 0;
            r = g_orig_RegCreateKeyExA(HKEY_CURRENT_USER, lpSubKey, 0, NULL, 0, KEY_ALL_ACCESS, NULL, phkResult, &disp);
            if (r == ERROR_SUCCESS && phkResult && *phkResult) {
                seed_default_hkcu_settings(*phkResult);
            }
        }
        if (r == ERROR_SUCCESS && phkResult) track_key_add(*phkResult);
        return r;
    }
    LONG r = g_orig_RegOpenKeyExA(hKey, lpSubKey, ulOptions, samDesired, phkResult);
    if (r == ERROR_SUCCESS && isRR && phkResult) track_key_add(*phkResult);
    return r;
}

static LONG WINAPI hk_RegCreateKeyExA(HKEY hKey, LPCSTR lpSubKey, DWORD Reserved, LPSTR lpClass,
                                      DWORD dwOptions, REGSAM samDesired, LPSECURITY_ATTRIBUTES lpSA,
                                      PHKEY phkResult, LPDWORD lpdwDisposition) {
    int isRR = (lpSubKey && str_istartswith(lpSubKey, RR_REG_PREFIX));
    if (g_cfgPortableReg && isRR && hKey == HKEY_LOCAL_MACHINE) {
        hKey = HKEY_CURRENT_USER;
    }
    LONG r = g_orig_RegCreateKeyExA(hKey, lpSubKey, Reserved, lpClass, dwOptions, samDesired, lpSA, phkResult, lpdwDisposition);
    if (r == ERROR_SUCCESS && isRR && phkResult) {
        track_key_add(*phkResult);
        if (str_ieq(lpSubKey, RR_REG_PREFIX)) seed_default_hkcu_settings(*phkResult);
    }
    return r;
}

static LONG WINAPI hk_RegQueryValueExA(HKEY hKey, LPCSTR lpValueName, LPDWORD lpReserved,
                                       LPDWORD lpType, LPBYTE lpData, LPDWORD lpcbData) {
    if (g_cfgPortableReg && track_key_contains(hKey) && lpValueName) {
        if (str_ieq(lpValueName, "Path")) {
            /* Road Rash (1996) uses small fixed ~80-byte path buffers when joining "<Path>/<asset>".
               If the game folder path is long (>45 chars), set CWD=g_gameDir and return "." so
               asset paths stay short ("./Text/enu.dll") and never overflow! */
            const char *retPath = g_gameDir;
            if (lstrlenA(g_gameDir) > 45) {
                SetCurrentDirectoryA(g_gameDir);
                retPath = ".";
            }
            DWORD needed = (DWORD)(lstrlenA(retPath) + 1);
            if (lpType) *lpType = REG_SZ;
            if (!lpData) {
                if (lpcbData) *lpcbData = needed;
                return ERROR_SUCCESS;
            }
            if (lpcbData && *lpcbData < needed) {
                *lpcbData = needed;
                return ERROR_MORE_DATA;
            }
            memcpy(lpData, retPath, needed);
            if (lpcbData) *lpcbData = needed;
            return ERROR_SUCCESS;
        }
        if (str_ieq(lpValueName, "CheckDialup")) {
            if (lpType) *lpType = REG_BINARY;
            if (lpData && lpcbData && *lpcbData >= 1) {
                lpData[0] = 0;
                *lpcbData = 1;
            } else if (lpcbData) {
                *lpcbData = 1;
            }
            return ERROR_SUCCESS;
        }
    }
    return g_orig_RegQueryValueExA(hKey, lpValueName, lpReserved, lpType, lpData, lpcbData);
}

static LONG WINAPI hk_RegSetValueExA(HKEY hKey, LPCSTR lpValueName, DWORD Reserved,
                                     DWORD dwType, const BYTE *lpData, DWORD cbData) {
    return g_orig_RegSetValueExA(hKey, lpValueName, Reserved, dwType, lpData, cbData);
}

static LONG WINAPI hk_RegCloseKey(HKEY hKey) {
    track_key_remove(hKey);
    return g_orig_RegCloseKey(hKey);
}

static LCID WINAPI hk_GetThreadLocale(void) {
    if (g_cfgLangOverride != 0) return g_cfgLangOverride;
    return g_orig_GetThreadLocale();
}

static int files_equal(const char *p1, const char *p2) {
    FILE *f1 = fopen(p1, "rb");
    FILE *f2 = fopen(p2, "rb");
    if (!f1 || !f2) {
        if (f1) fclose(f1);
        if (f2) fclose(f2);
        return 0;
    }
    int eq = 1;
    unsigned char b1[4096], b2[4096];
    for (;;) {
        size_t n1 = fread(b1, 1, sizeof(b1), f1);
        size_t n2 = fread(b2, 1, sizeof(b2), f2);
        if (n1 != n2 || memcmp(b1, b2, n1) != 0) { eq = 0; break; }
        if (n1 == 0) break;
    }
    fclose(f1);
    fclose(f2);
    return eq;
}

static void backup_saves_folder(void) {
    if (!g_cfgSavesFolder || !g_savesDir[0]) return;
    char bakDir[MAX_PATH], pattern[MAX_PATH];
    snprintf(bakDir, sizeof(bakDir), "%s\\_backups", g_savesDir);
    snprintf(pattern, sizeof(pattern), "%s\\*.rrs", g_savesDir);

    WIN32_FIND_DATAA fd;
    HANDLE hf = FindFirstFileA(pattern, &fd);
    if (hf == INVALID_HANDLE_VALUE) return;
    CreateDirectoryA(bakDir, NULL);

    do {
        if (fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) continue;
        char src[MAX_PATH], b1[MAX_PATH], b2[MAX_PATH], b3[MAX_PATH];
        snprintf(src, sizeof(src), "%s\\%s", g_savesDir, fd.cFileName);
        snprintf(b1,  sizeof(b1),  "%s\\%s.bak1", bakDir, fd.cFileName);
        snprintf(b2,  sizeof(b2),  "%s\\%s.bak2", bakDir, fd.cFileName);
        snprintf(b3,  sizeof(b3),  "%s\\%s.bak3", bakDir, fd.cFileName);
        if (!files_equal(src, b1)) {
            MoveFileExA(b2, b3, MOVEFILE_REPLACE_EXISTING);
            MoveFileExA(b1, b2, MOVEFILE_REPLACE_EXISTING);
            CopyFileA(src, b1, FALSE);
        }
    } while (FindNextFileA(hf, &fd));
    FindClose(hf);
}

static BOOL WINAPI hk_GetOpenFileNameA(LPOPENFILENAMEA lpofn) {
    if (g_cfgSavesFolder && lpofn) {
        CreateDirectoryA(g_savesDir, NULL);
        lpofn->lpstrInitialDir = g_savesDir;
        lpofn->Flags |= OFN_NOCHANGEDIR;
    }
    return g_orig_GetOpenFileNameA(lpofn);
}

static BOOL WINAPI hk_GetSaveFileNameA(LPOPENFILENAMEA lpofn) {
    if (g_cfgSavesFolder && lpofn) {
        CreateDirectoryA(g_savesDir, NULL);
        lpofn->lpstrInitialDir = g_savesDir;
        lpofn->Flags |= OFN_NOCHANGEDIR;
    }
    BOOL ok = g_orig_GetSaveFileNameA(lpofn);
    if (ok && g_cfgSavesFolder) backup_saves_folder();
    return ok;
}

/* ============================================================================
 * 4. Instant Clean Alt+F4 / Window Close / Alt+Tab Fix
 * ============================================================================ */
static void clean_exit_game(const char *reason) {
    static volatile LONG exiting = 0;
    if (InterlockedExchange(&exiting, 1) != 0) return;
    ux_log("[Exit] Clean exit triggered (%s)", reason);
    if (g_midiOpen) hk_midiStreamClose(RR_MIDI_HANDLE);
    backup_saves_folder();
    ux_log("=== RoadRashUX clean shutdown ===");
    ExitProcess(0);
}

static LRESULT CALLBACK ux_keyboard_hook(int code, WPARAM wParam, LPARAM lParam) {
    if (code >= 0) {
        /* Catch Alt+F4 keydown cleanly anywhere (menus, videos, mid-race) */
        int isAlt  = (lParam & (1 << 29)) != 0;
        int isUp   = (lParam & (1 << 31)) != 0;
        if (wParam == VK_F4 && isAlt && !isUp) {
            clean_exit_game("Alt+F4 keyboard hook");
            return 1;
        }
        /* Do NOT block Alt+Tab (original ROADRASH.EXE hook blocked VK_TAB + Alt) */
    }
    return CallNextHookEx(g_uxKbdHook, code, wParam, lParam);
}

static HHOOK WINAPI hk_SetWindowsHookExA(int idHook, HOOKPROC lpfn, HINSTANCE hmod, DWORD dwThreadId) {
    if (idHook == WH_KEYBOARD) {
        ux_log("[Window] Replaced ROADRASH WH_KEYBOARD hook (enables Alt+F4 & Alt+Tab)");
        g_uxKbdHook = g_orig_SetWindowsHookExA(idHook, ux_keyboard_hook, NULL, GetCurrentThreadId());
        return g_uxKbdHook;
    }
    return g_orig_SetWindowsHookExA(idHook, lpfn, hmod, dwThreadId);
}

static LRESULT CALLBACK hk_RashWndProc(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam) {
    if (msg == WM_CLOSE) {
        clean_exit_game("WM_CLOSE");
        return 0;
    }
    if (msg == WM_SYSCOMMAND && ((wParam & 0xFFF0) == SC_CLOSE)) {
        clean_exit_game("WM_SYSCOMMAND SC_CLOSE");
        return 0;
    }
    if (msg == WM_SYSKEYDOWN && wParam == VK_F4 && (lParam & (1 << 29))) {
        clean_exit_game("WM_SYSKEYDOWN Alt+F4");
        return 0;
    }
    return g_origRashWndProc ? g_origRashWndProc(hwnd, msg, wParam, lParam)
                             : DefWindowProcA(hwnd, msg, wParam, lParam);
}

static DWORD WINAPI alt_f4_monitor_thread(LPVOID param) {
    (void)param;
    DWORD myPid = GetCurrentProcessId();
    /* Wait briefly at startup so an old held key doesn't trigger immediately */
    Sleep(400);
    for (;;) {
        Sleep(40);
        if ((GetAsyncKeyState(VK_F4) & 0x8000) && (GetAsyncKeyState(VK_MENU) & 0x8000)) {
            HWND fg = GetForegroundWindow();
            if (fg) {
                DWORD pid = 0;
                GetWindowThreadProcessId(fg, &pid);
                if (pid == myPid) {
                    clean_exit_game("Alt+F4 hotkey");
                    return 0;
                }
            }
        }
    }
    return 0;
}

static int is_rash_root(HWND h) {
    if (!h) return 0;
    char cls[64] = {0};
    GetClassNameA(h, cls, sizeof(cls));
    return str_ieq(cls, "RashRoot");
}

static LRESULT CALLBACK ux_getmsg_hook(int code, WPARAM wParam, LPARAM lParam) {
    if (code >= 0 && lParam) {
        MSG *m = (MSG *)lParam;
        if (m->message == WM_SYSKEYDOWN && m->wParam == VK_F4 && (m->lParam & (1 << 29))) {
            clean_exit_game("WH_GETMESSAGE Alt+F4");
        } else if (m->message == WM_CLOSE && is_rash_root(m->hwnd)) {
            clean_exit_game("WH_GETMESSAGE WM_CLOSE");
        } else if (m->message == WM_SYSCOMMAND && ((m->wParam & 0xFFF0) == SC_CLOSE) && is_rash_root(m->hwnd)) {
            clean_exit_game("WH_GETMESSAGE SC_CLOSE");
        }
    }
    return CallNextHookEx(g_uxGetMsgHook, code, wParam, lParam);
}

static LRESULT CALLBACK ux_callwnd_hook(int code, WPARAM wParam, LPARAM lParam) {
    if (code >= 0 && lParam) {
        CWPSTRUCT *cwp = (CWPSTRUCT *)lParam;
        if (cwp->message == WM_SYSKEYDOWN && cwp->wParam == VK_F4 && (cwp->lParam & (1 << 29))) {
            clean_exit_game("WH_CALLWNDPROC Alt+F4");
        } else if (cwp->message == WM_CLOSE && is_rash_root(cwp->hwnd)) {
            clean_exit_game("WH_CALLWNDPROC WM_CLOSE");
        } else if (cwp->message == WM_SYSCOMMAND && ((cwp->wParam & 0xFFF0) == SC_CLOSE) && is_rash_root(cwp->hwnd)) {
            clean_exit_game("WH_CALLWNDPROC SC_CLOSE");
        }
    }
    return CallNextHookEx(g_uxCallWndHook, code, wParam, lParam);
}

static ATOM WINAPI hk_RegisterClassA(const WNDCLASSA *lpWndClass) {
    if (lpWndClass && lpWndClass->lpszClassName && !IS_INTRESOURCE(lpWndClass->lpszClassName) &&
        str_ieq(lpWndClass->lpszClassName, "RashRoot") && lpWndClass->lpfnWndProc) {
        WNDCLASSA wc = *lpWndClass;
        g_origRashWndProc = wc.lpfnWndProc;
        wc.lpfnWndProc = hk_RashWndProc;
        DWORD tid = GetCurrentThreadId();
        if (!g_uxGetMsgHook && g_orig_SetWindowsHookExA)
            g_uxGetMsgHook = g_orig_SetWindowsHookExA(WH_GETMESSAGE, ux_getmsg_hook, NULL, tid);
        if (!g_uxCallWndHook && g_orig_SetWindowsHookExA)
            g_uxCallWndHook = g_orig_SetWindowsHookExA(WH_CALLWNDPROC, ux_callwnd_hook, NULL, tid);
        ux_log("[Window] Wrapped RashRoot WndProc + installed thread WH_GETMESSAGE/WH_CALLWNDPROC + Alt+F4 monitor");
        HANDLE ht = CreateThread(NULL, 0, alt_f4_monitor_thread, NULL, 0, NULL);
        if (ht) CloseHandle(ht);
        return g_orig_RegisterClassA(&wc);
    }
    return g_orig_RegisterClassA(lpWndClass);
}

static int check_msg_for_exit(const MSG *m) {
    if (!m) return 0;
    if (m->message == WM_SYSKEYDOWN && m->wParam == VK_F4 && (m->lParam & (1 << 29))) {
        clean_exit_game("Message Alt+F4");
        return 1;
    }
    if (m->message == WM_CLOSE && is_rash_root(m->hwnd)) {
        clean_exit_game("Message WM_CLOSE");
        return 1;
    }
    if (m->message == WM_SYSCOMMAND && ((m->wParam & 0xFFF0) == SC_CLOSE) && is_rash_root(m->hwnd)) {
        clean_exit_game("Message SC_CLOSE");
        return 1;
    }
    return 0;
}

static BOOL WINAPI hk_PeekMessageA(LPMSG lpMsg, HWND hWnd, UINT wMsgFilterMin, UINT wMsgFilterMax, UINT wRemoveMsg) {
    BOOL res = g_orig_PeekMessageA(lpMsg, hWnd, wMsgFilterMin, wMsgFilterMax, wRemoveMsg);
    if (res && lpMsg) check_msg_for_exit(lpMsg);
    return res;
}

static LRESULT WINAPI hk_DispatchMessageA(const MSG *lpMsg) {
    if (lpMsg) check_msg_for_exit(lpMsg);
    return g_orig_DispatchMessageA(lpMsg);
}

/* ============================================================================
 * PE IAT Patcher (ROADRASH.EXE)
 * ============================================================================ */
static void *iat_hook(HMODULE mod, const char *targetDll, const char *targetFn, void *newFn) {
    BYTE *base = (BYTE *)mod;
    IMAGE_DOS_HEADER *dos = (IMAGE_DOS_HEADER *)base;
    if (dos->e_magic != IMAGE_DOS_SIGNATURE) return NULL;
    IMAGE_NT_HEADERS32 *nt = (IMAGE_NT_HEADERS32 *)(base + dos->e_lfanew);
    if (nt->Signature != IMAGE_NT_SIGNATURE) return NULL;

    DWORD impRva = nt->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_IMPORT].VirtualAddress;
    if (!impRva) return NULL;

    IMAGE_IMPORT_DESCRIPTOR *desc = (IMAGE_IMPORT_DESCRIPTOR *)(base + impRva);
    for (; desc->Name; desc++) {
        const char *dllName = (const char *)(base + desc->Name);
        if (!str_ieq(dllName, targetDll)) continue;

        IMAGE_THUNK_DATA32 *origThunk = (IMAGE_THUNK_DATA32 *)(base + (desc->OriginalFirstThunk ? desc->OriginalFirstThunk : desc->FirstThunk));
        IMAGE_THUNK_DATA32 *iatThunk  = (IMAGE_THUNK_DATA32 *)(base + desc->FirstThunk);

        for (; origThunk->u1.AddressOfData; origThunk++, iatThunk++) {
            if (IMAGE_SNAP_BY_ORDINAL32(origThunk->u1.Ordinal)) continue;
            IMAGE_IMPORT_BY_NAME *imp = (IMAGE_IMPORT_BY_NAME *)(base + origThunk->u1.AddressOfData);
            if (strcmp((const char *)imp->Name, targetFn) == 0) {
                void *oldFn = (void *)(UINT_PTR)iatThunk->u1.Function;
                DWORD oldProt = 0;
                if (VirtualProtect(&iatThunk->u1.Function, sizeof(DWORD), PAGE_READWRITE, &oldProt)) {
                    iatThunk->u1.Function = (DWORD)(UINT_PTR)newFn;
                    VirtualProtect(&iatThunk->u1.Function, sizeof(DWORD), oldProt, &oldProt);
                    return oldFn;
                }
            }
        }
    }
    return NULL;
}

static void install_iat_hooks(void) {
    HMODULE exe = GetModuleHandleA(NULL);
    if (!exe) return;

    /* 1. MIDI Volume Fix & SoundFont Engine hooks */
    g_orig_midiStreamOpen         = (PFN_midiStreamOpen)        iat_hook(exe, "WINMM.dll", "midiStreamOpen",         (void *)hk_midiStreamOpen);
    g_orig_midiStreamClose        = (PFN_midiStreamClose)       iat_hook(exe, "WINMM.dll", "midiStreamClose",        (void *)hk_midiStreamClose);
    g_orig_midiStreamOut          = (PFN_midiStreamOut)         iat_hook(exe, "WINMM.dll", "midiStreamOut",          (void *)hk_midiStreamOut);
    g_orig_midiStreamPause        = (PFN_midiStreamPause)       iat_hook(exe, "WINMM.dll", "midiStreamPause",        (void *)hk_midiStreamPause);
    g_orig_midiStreamRestart      = (PFN_midiStreamRestart)     iat_hook(exe, "WINMM.dll", "midiStreamRestart",      (void *)hk_midiStreamRestart);
    g_orig_midiStreamProperty     = (PFN_midiStreamProperty)    iat_hook(exe, "WINMM.dll", "midiStreamProperty",     (void *)hk_midiStreamProperty);
    g_orig_midiOutPrepareHeader   = (PFN_midiOutPrepareHeader)  iat_hook(exe, "WINMM.dll", "midiOutPrepareHeader",   (void *)hk_midiOutPrepareHeader);
    g_orig_midiOutUnprepareHeader = (PFN_midiOutUnprepareHeader)iat_hook(exe, "WINMM.dll", "midiOutUnprepareHeader", (void *)hk_midiOutUnprepareHeader);
    g_orig_midiOutReset           = (PFN_midiOutReset)          iat_hook(exe, "WINMM.dll", "midiOutReset",           (void *)hk_midiOutReset);
    g_orig_midiOutSetVolume       = (PFN_midiOutSetVolume)      iat_hook(exe, "WINMM.dll", "midiOutSetVolume",       (void *)hk_midiOutSetVolume);
    ux_log("[Audio] MIDI IAT hooks installed (mode=%d, soundfont='%s')", (int)g_cfgMidiMode, g_cfgSoundFont);

    /* 2. XInput Controller hooks */
    g_orig_joyGetDevCapsA    = (PFN_joyGetDevCapsA)   iat_hook(exe, "WINMM.dll", "joyGetDevCapsA",    (void *)hk_joyGetDevCapsA);
    g_orig_joyGetPosEx       = (PFN_joyGetPosEx)      iat_hook(exe, "WINMM.dll", "joyGetPosEx",       (void *)hk_joyGetPosEx);
    g_orig_joySetCapture     = (PFN_joySetCapture)    iat_hook(exe, "WINMM.dll", "joySetCapture",     (void *)hk_joySetCapture);
    g_orig_joyReleaseCapture = (PFN_joyReleaseCapture)iat_hook(exe, "WINMM.dll", "joyReleaseCapture", (void *)hk_joyReleaseCapture);
    ux_log("[Controller] Joystick IAT hooks installed (EnableXInput=%d)", g_cfgEnableXInput);

    /* 3. Portable Registry hooks */
    if (g_cfgPortableReg) {
        g_orig_RegOpenKeyExA    = (PFN_RegOpenKeyExA)   iat_hook(exe, "ADVAPI32.dll", "RegOpenKeyExA",    (void *)hk_RegOpenKeyExA);
        g_orig_RegCreateKeyExA  = (PFN_RegCreateKeyExA) iat_hook(exe, "ADVAPI32.dll", "RegCreateKeyExA",  (void *)hk_RegCreateKeyExA);
        g_orig_RegQueryValueExA = (PFN_RegQueryValueExA)iat_hook(exe, "ADVAPI32.dll", "RegQueryValueExA", (void *)hk_RegQueryValueExA);
        g_orig_RegSetValueExA   = (PFN_RegSetValueExA)  iat_hook(exe, "ADVAPI32.dll", "RegSetValueExA",   (void *)hk_RegSetValueExA);
        g_orig_RegCloseKey      = (PFN_RegCloseKey)     iat_hook(exe, "ADVAPI32.dll", "RegCloseKey",      (void *)hk_RegCloseKey);
        ux_log("[Portable] Registry HKLM->HKCU + dynamic Path='%s' hooks active", g_gameDir);
    }

    /* 4. Language Override hook */
    if (g_cfgLangOverride != 0) {
        g_orig_GetThreadLocale = (PFN_GetThreadLocale)iat_hook(exe, "KERNEL32.dll", "GetThreadLocale", (void *)hk_GetThreadLocale);
        ux_log("[Language] Override LCID=0x%04X active", (unsigned)g_cfgLangOverride);
    }

    /* 5. Dedicated SAVES\ folder hook */
    if (g_cfgSavesFolder) {
        CreateDirectoryA(g_savesDir, NULL);
        g_orig_GetOpenFileNameA = (PFN_GetOpenFileNameA)iat_hook(exe, "comdlg32.dll", "GetOpenFileNameA", (void *)hk_GetOpenFileNameA);
        g_orig_GetSaveFileNameA = (PFN_GetSaveFileNameA)iat_hook(exe, "comdlg32.dll", "GetSaveFileNameA", (void *)hk_GetSaveFileNameA);
        ux_log("[Saves] Redirected Save/Load dialogs to '%s' (auto-backup enabled)", g_savesDir);
    }

    /* 6. Clean Alt+F4 / WM_CLOSE / Alt+Tab hooks */
    g_orig_SetWindowsHookExA = (PFN_SetWindowsHookExA)iat_hook(exe, "USER32.dll", "SetWindowsHookExA", (void *)hk_SetWindowsHookExA);
    g_orig_RegisterClassA    = (PFN_RegisterClassA)   iat_hook(exe, "USER32.dll", "RegisterClassA",    (void *)hk_RegisterClassA);
    g_orig_PeekMessageA      = (PFN_PeekMessageA)     iat_hook(exe, "USER32.dll", "PeekMessageA",      (void *)hk_PeekMessageA);
    g_orig_DispatchMessageA  = (PFN_DispatchMessageA) iat_hook(exe, "USER32.dll", "DispatchMessageA",  (void *)hk_DispatchMessageA);
    ux_log("[Window] Alt+F4 / Close / Alt+Tab hooks installed");
}

/* ============================================================================
 * DLL Entry Point
 * ============================================================================ */
BOOL WINAPI DllMain(HINSTANCE hInst, DWORD reason, LPVOID reserved) {
    if (reason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(hInst);
        InitializeCriticalSection(&g_midiCS);
        InitializeCriticalSection(&g_regCS);

        GetModuleFileNameA(hInst, g_gameDir, MAX_PATH);
        char *slash = strrchr(g_gameDir, '\\');
        if (slash) *slash = 0;

        char exePath[MAX_PATH] = {0};
        GetModuleFileNameA(NULL, exePath, MAX_PATH);
        const char *exeName = strrchr(exePath, '\\');
        exeName = exeName ? (exeName + 1) : exePath;
        g_isRoadRash = str_ieq(exeName, "ROADRASH.EXE");

        if (g_isRoadRash) {
            snprintf(g_iniPath, sizeof(g_iniPath), "%s\\roadrash_ux.ini", g_gameDir);
            snprintf(g_savesDir, sizeof(g_savesDir), "%s\\SAVES", g_gameDir);
            char uxDir[MAX_PATH];
            snprintf(uxDir, sizeof(uxDir), "%s\\UX", g_gameDir);
            CreateDirectoryA(uxDir, NULL);
            snprintf(g_logPath, sizeof(g_logPath), "%s\\UX\\roadrash_ux.log", g_gameDir);

            FILE *f = fopen(g_logPath, "w");
            if (f) {
                fprintf(f, "=== RoadRashUX (AWEMAN32 hook loader) initialized ===\n");
                fprintf(f, "GameDir: %s\n", g_gameDir);
                fclose(f);
            }

            load_config();
            install_iat_hooks();
        }
    } else if (reason == DLL_PROCESS_DETACH) {
        if (g_isRoadRash) {
            if (reserved == NULL && g_midiOpen) hk_midiStreamClose(RR_MIDI_HANDLE);
            backup_saves_folder();
            ux_log("=== RoadRashUX clean shutdown ===");
        }
        if (reserved == NULL) {
            DeleteCriticalSection(&g_midiCS);
            DeleteCriticalSection(&g_regCS);
        }
    }
    return TRUE;
}
