# Infinity/Creating upstream

- Repository: https://github.com/Frollsy/infinity-creating
- Author credit: Bingshuang412（冰霜，QQ 昵称）
- License: MIT, Copyright (c) 2026 Frollsy
- Runtime license copy: [InfinityCreating-LICENSE.txt](../Assets/StreamingAssets/Notices/InfinityCreating-LICENSE.txt)

The complete supplied IC runtime (114 C# source files and its shaders) is
retained under `Assets/Vision/Runtime/ICPlayer/Upstream` and
`Assets/Resources/ICPlayer`. Its namespace and shader names are relocated to
`InfinityCreatingPlayer` to prevent linking to the older split adapter.
`Tools/vendor_ic_player.py` records each compatibility/host insertion and
`ic-player-source.json` records the input and output SHA-256 hashes. Original
copyright headers and the MIT license are retained.

The earlier components under `Assets/Vision/Runtime/IC` remain available for
comparison tests. Normal gameplay now enters the complete player through
`WholeIcPlayback.cs`; VE owns selection, progression, the gauge and record
policy, while IC owns the playing clock, judgement and rendering.

The complete upstream Unity project (including its editor setup and project
settings) remains a local reference under `ThirdParty/infinity-creating/`.
That checkout is ignored by Git and is not required to compile VE.

For reference work, clone upstream locally:

```bash
git clone https://github.com/Frollsy/infinity-creating.git ThirdParty/infinity-creating
```

Do this only if that directory does not already exist. Earlier adaptations
were made from a locally supplied ZIP; its upstream commit was not recorded.
The vendored runtime compiles without that checkout. Re-vendoring requires
the supplied source; the source manifest identifies the exact file bytes.

Retained upstream third-party notices: KuroakiGimmick timing/rendering/scoring
reference (WTFPL), Unity runtime terms, and GameMaker Old Film shader equations
by Xor. These notices do not relicense original vivid/stasis game content.
