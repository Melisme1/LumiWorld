# 5. Sound Design (LumiWorld)

## 5.1. Audio Vision, Design Pillars, and Platform Scope

The audio architecture for LumiWorld is tailored for relaxed, self-paced island building on Windows PC (stereo speakers or headphones). All playback runs natively on Unity's built-in Audio Engine without third-party middleware such as FMOD or Wwise. Background music remains gentle and supportive, island-specific ambience establishes the mood of each biome, and responsive one-shot sound effects confirm every player action.

| Audio Pillar | Implementation Principle |
| :--- | :--- |
| **Calm pacing** | Mellow looping tracks with smooth volume cross-fades; no jarring audio spikes or abrupt stingers. |
| **Audible sense of place** | Each of the 5 islands has its own ambient loop (including dynamic Day/Night cross-fading on Island 5 Solumbra), paired with camera-proximity stream audio near player-placed rivers and island-scoped creature calls. |
| **Immediate tactile response** | Distinct short audio cues confirm UI button clicks, card drags, terrain/biome placement, weather remedies, and Coin/Gem transactions. |

*Table 125. Core audio design pillars for LumiWorld.*

---

## 5.2. Background Music (BGM)

Seven MP3 tracks handle all application states, cross-fading smoothly across Login/Menu, World Map, and Island gameplay.

| Track(s) | Active Game State | Playback Behavior |
| :--- | :--- | :--- |
| `ingame1` – `ingame5` (5 tracks) | Island gameplay (`MapBuilding`) | Continuous sequential playlist rotation |
| `worldmap` (1 track) | World Map overview | Continuous seamless loop |
| `waitgame` (1 track) | Login, Main Menu, Visit mode, and loading screens | Continuous seamless loop |

*Table 126. Background music tracks and playback contexts.*

---

## 5.3. Ambience, Gameplay SFX, and Creature Voices

All runtime sound effects, ambient loops, and voices are managed centrally by `GameAudioManager.cs`, complemented by `RhythmProceduralAudio.cs` for the Wild Alpha rhythm minigame.

| Sound Group | Count / Scope | Behavior and Trigger |
| :--- | :--- | :--- |
| **Island ambience** | 7 loops | Gentle ocean waves plus dedicated Starter, Wet, Ember Dune, Frostveil, and Solumbra Day/Night ambient loops (Solumbra blends smoothly via `GlobalDayNightRuntime.NightBlend`). |
| **River proximity ambience** | 1 active loop | Soft trickling stream linked strictly to player-placed `River` tiles (`RiverNetworkManager`); volume scales with camera proximity, while marsh, desert, and volcanic textures live inside each island's primary ambient loop. |
| **Natural incidents** | 16 loops | Weather and disaster loops filtered strictly to the island currently viewed by the camera: Starter (Drought, Forest Fire, Rain Squall), Wet (Cyclone, Damp Mist, Monsoon Tempest), Ember Dune (Sandstorm, Heatwave, Volcanic Eruption), Frostveil (Frost Gale, Blizzard, Hailstorm), and Solumbra (Solar Eclipse, Lunar Eclipse, Solar Storm, Umbral Corruption). |
| **Building & card placement** | One-shot cues | Card pickup, terrain placement (including Frostveil ice and Solumbra Eden/Mothhaven/Starwell variants), river placement, building placement, raise/lower terrain, Terra-Revert, and land expansion. |
| **Weather remedies** | One-shot cues | Dedicated cues for Rain, Pouring Rain, Wind Sweep, Thermal Warmth, Rainbow Sunbreak, Solumbra Shift, and Divine Revival. |
| **Economy & progression** | One-shot cues | Shared Coin/Gem spend chime, creature/card/hybrid discovery fanfare, progression/achievement claim cue, and land expansion feedback. |
| **Creature voices** | 54 unique calls | Distinct synthesized voices for all 54 base species across Islands 1–5 (16 on Starter/Wet, 16 on Ember Dune, 8 on Frostveil, 14 on Solumbra), triggered on placement and periodically on the currently viewed island (the 12 hybrid species currently share fallback placement cues). |
| **Day/Night phase shift** | Procedural + 2 WAVs | `GameAudioManager` plays synthesized Day/Night transition chords and `SolumbraShift` cues via `GlobalDayNightRuntime.PhaseChanged`, paired with `ShiftDay.wav` and `ShiftNight.wav` for phase-shift VFX. |
| **UI feedback** | One-shot click | Soft click sound automatically attached to interactive UI buttons across scenes. |
| **Wild Alpha minigame** | 9 cached clips | Pentatonic kalimba arrow tones (`C4`, `E4`, `G4`, `B4`), spirit wind-chime accuracy cues (`Perfect`/`Great`), low thuds (`Miss`/`WrongKey`), and a C-major arpeggio `VictoryFanfare` (`RhythmProceduralAudio.cs`). |

*Table 127. Complete runtime sound groups across ambience, SFX, and creature voices.*

---

## 5.4. Mixing Hierarchy, Technical Format, and Audio Settings

**Audio assets and runtime synthesis.** The shipping build includes only 9 external audio files: 7 MP3 music tracks (`Assets/Project/Resources/Audio/`) and 2 WAV VFX clips (`Assets/Acs/Resources/VFX/ShiftDay.wav`, `ShiftNight.wav`). At startup, `GameAudioManager` procedurally synthesizes all ambient loops, gameplay SFX, 16 disaster loops, and 54 creature voices in mono (22.05 kHz for loops; 44.1 kHz for crisp one-shots). `RhythmProceduralAudio` generates and caches its 9 minigame cues on first use. This hybrid approach keeps build size compact and avoids third-party SFX licensing overhead.

**Mixing priority and ducking.** Audio plays in 2D stereo (`spatialBlend = 0`) with smooth volume fades, island-based spatial filtering, and cooldown throttling on rapid triggers (Coin/Gem bursts, `SolumbraShift`, creature chirps). Island ambience and ocean waves duck automatically during active disasters or near rivers so gameplay cues remain clearly audible.

| Priority | Sound Group | Mixing Role |
| :---: | :--- | :--- |
| **1 (Highest)** | Natural incident loops and weather remedies | Always prominent over ambience and music during active events |
| **2** | UI clicks, economy rewards, and Wild Alpha minigame cues | Crisp foreground feedback with rapid-trigger throttling |
| **3** | Card/building placement SFX and island-scoped creature voices | Clear mid-ground gameplay confirmation |
| **4** | River proximity and island ambience (including ocean waves) | Contextual environmental bed; ducks automatically near rivers or incidents |
| **5 (Lowest)** | Background music (`ingame1–5`, `worldmap`, `waitgame`) | Soft atmospheric layer beneath interactive cues |

*Table 128. Runtime audio mixing priority hierarchy.*

**Settings and accessibility.** Players can independently adjust Music (default 70%) and Effects (default 85%) or toggle global Mute inside Settings, persisted via `PlayerPrefs` while internal master volume remains at 100%. Because LumiWorld contains no spoken dialogue, no voice localization is required, and every gameplay alert is paired with visual indicators so no mechanic relies on audio alone (NFR-07).
