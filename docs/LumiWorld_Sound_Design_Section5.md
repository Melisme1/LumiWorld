# 5. Sound Design (Game Projects)

## 5.1. Audio Vision, Pillars, and Platform Constraints
LumiWorld runs natively on Unity's built-in Audio Engine for Windows PC (stereo speakers/headphones, no FMOD/Wwise middleware).

| Audio Pillar | Design Rule |
| :--- | :--- |
| Calm pacing | Smooth fade-in/fade-out loops; zero harsh volume spikes. |
| Audible sense of place | 5 distinct island ambients (Solumbra blends Day/Night), proximity stream for River cards, and island-scoped creature voices. |
| Immediate tactile response | Distinct one-shot cues for UI clicks, card drags, terrain/biome placement, remedies, and Coin/Gem transactions. |

*Table 125. Audio design pillars*

## 5.2. Music
7 MP3 tracks cover all states with smooth cross-fading:
- ingame1 to ingame5 (5 tracks): Own island (MapBuilding), rotating playlist loop.
- worldmap (1 track): World Map screen, continuous loop.
- waitgame (1 track): Login, Main Menu, Visit view, and loading, continuous loop.

*Table 126. Background music cues*

## 5.3. Ambience, Sound Effects, and Voices
Managed by GameAudioManager.cs and RhythmProceduralAudio.cs:
- **Island ambience (7 loops):** Ocean waves + Starter, Wet, Ember Dune, Frostveil, Solumbra Day/Night (GlobalDayNightRuntime.NightBlend).
- **River proximity ambience (1 active loop):** Trickling stream near player-placed River tiles (RiverNetworkManager); marsh/desert/volcano ambience is carried by each island's main loop.
- **Natural incidents (16 loops, island-filtered):** Starter (Drought, ForestFire, RainSquall), Wet (Cyclone, DampMist, MonsoonTempest), Ember Dune (Sandstorm, Heatwave, VolcanicEruption), Frostveil (FrostGale, Blizzard, Hailstorm), Solumbra (SolarEclipse, LunarEclipse, SolarStorm, UmbralCorruption).
- **Building & cards (one-shots):** Pickup, Nature placement (incl. Frostveil & Solumbra Eden/Mothhaven/Starwell variants), river, building, raise/lower land, Terra-Revert, land expansion.
- **Weather remedies (one-shots):** Rain, Pouring Rain, Wind Sweep, Thermal Warmth, Rainbow Sunbreak, Solumbra Shift, Divine Revival.
- **Economy & progression (one-shots):** Shared Coin/Gem spend, creature/card/hybrid discovery fanfare, achievement/progression claim.
- **Creature voices (54 unique calls, island-filtered):** 16 Starter/Wet + 16 Ember Dune + 8 Frostveil + 14 Solumbra base species (12 hybrids use fallback placement cues).
- **Day/Night shift:** Synthesized transition chords & SolumbraShift via PhaseChanged, plus ShiftDay.wav & ShiftNight.wav for VFX.
- **UI feedback:** Auto-hooked soft click on interactive buttons.
- **Wild Alpha minigame (9 cached clips):** 4 pentatonic kalimba notes (C4/E4/G4/B4), Perfect/Great chimes, Miss/WrongKey thuds, VictoryFanfare (RhythmProceduralAudio.cs).

*Table 127. Ambience, gameplay SFX, and creature voice groups*

## 5.4. Mixing, Technical Specifications, and Audio Settings
- **External assets:** 9 files total (7 MP3 BGM + ShiftDay.wav, ShiftNight.wav). All other loops, SFX, and 54 voices are synthesized in mono (22.05 kHz loops, 44.1 kHz one-shots) at startup.
- **Mixing priority (2D stereo, smooth fades, cooldown throttling):**
  1. Natural incident loops & weather remedies (highest)
  2. UI clicks, economy rewards & Wild Alpha minigame cues
  3. Card/building placement & island-scoped creature voices
  4. River proximity & island/ocean ambience (ducks during incidents or near rivers)
  5. Background music (ingame1-5, worldmap, waitgame) (lowest)
- **Settings & Accessibility:** Music (default 70%), Effects (default 85%), global Mute persisted in PlayerPrefs (master 100%). Zero voice-over (no audio localization needed); all alerts have visual cues (NFR-07).

---

# Supplementary Tables for Report Merge (Table 124, Table 28, Table 29)

## IV.4.7 — Table 124 (Audio Asset Credits & Licenses)

| Asset / Scope | Source / Author | License / Usage Rights |
| :--- | :--- | :--- |
| **Background Music (7 MP3s):** ingame1-5.mp3, worldmap.mp3, waitgame.mp3 | Generated via **Suno AI** (team-prompted and curated for LumiWorld) | Suno AI usage (academic Capstone / commercial plan as applicable) |
| **Day/Night Phase-Shift SFX (2 WAVs):** ShiftDay.wav, ShiftNight.wav | **In-house original audio** created by team member (Khang) | Original project asset (100% team-owned, no third-party license required) |
| **Ambience, Gameplay SFX, 16 Disasters, 54 Creature Voices & Minigame Audio** | **In-house C# Procedural Synthesis** (GameAudioManager.cs, RhythmProceduralAudio.cs) | Original project code (100% team-owned, zero external license dependency) |

## II.6.3 — Table 28 (Audio Development Tools)

| Category | Tool | Purpose in LumiWorld |
| :--- | :--- | :--- |
| **Audio Engine & SFX Synthesis** | **Unity Built-in Audio Engine + C# Procedural Audio (AudioClip.Create)** | Runtime 2D mixing, island-scoped ambience/disaster loops, and real-time procedural synthesis of SFX, 54 creature calls, and Wild Alpha minigame cues without external middleware. |
| **Music Generation** | **Suno AI** | Generating the 7 cozy/ambient MP3 background music tracks (ingame1-5, worldmap, waitgame). |

## II.7 — Table 29 (AI Usage Disclosure — Audio)

| AI Tool | Scope of Usage | Human Verification & Integration |
| :--- | :--- | :--- |
| **Suno AI** | Generated 7 background music tracks (ingame1-5.mp3, worldmap.mp3, waitgame.mp3). | Team authored prompts, curated calm tracks matching each scene's mood, verified seamless looping, and integrated cross-fade playback in GameAudioManager.cs. |
