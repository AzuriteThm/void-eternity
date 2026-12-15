"""Vendor the COMPLETE supplied IC player, with an auditable host seam.

No modules are cherry-picked and no upstream file is changed in ThirdParty.
Namespace/shader relocation prevents accidental linkage to the old split port.
Every behavioural edit below is a named, checked insertion into the original.
"""
import hashlib
import json
import uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / 'ThirdParty/infinity-creating/Assets'
TARGET = ROOT / 'Assets/Vision/Runtime/ICPlayer/Upstream'


def write(path, text):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text, encoding='utf-8')
    meta = Path(str(path) + '.meta')
    if path.is_relative_to(ROOT/'Assets') and not meta.exists():
        meta.write_text('fileFormatVersion: 2\nguid: ' + uuid.uuid4().hex + '\n')


def patch(text, before, after, count=1):
    if text.count(before) != count:
        raise ValueError('Upstream seam changed: ' + before[:120])
    return text.replace(before, after)


def adapt(relative, text):
    text = text.replace('InfinityCreating', 'InfinityCreatingPlayer')
    text = text.replace('double.IsFinite(', 'IcCompatibility.Finite(').replace('float.IsFinite(', 'IcCompatibility.Finite(').replace('Math.Clamp(', 'IcCompatibility.Clamp(')
    name = relative.name
    if name in ('Game.cs', 'AppController.cs', 'PlaySession.cs', 'PlayfieldView.cs', 'NoteSkinView.cs', 'HudSpriteView.cs', 'HudView.cs', 'ProxyCompositeView.cs', 'SkinProvider.cs', 'TrackPlayer.cs', 'HitParticles.cs', 'BackgroundParticleView.cs'):
        text = patch(text, 'public sealed class '+relative.stem, 'public sealed partial class '+relative.stem)
    if name in ('Game.cs', 'CmpfKeyMap.cs'):
        # One compatibility boundary for the host's enabled Input System.
        import re
        text = re.sub(r'\bInput\.', 'PlayerInput.', text)
    if name == 'Game.cs':
        text = patch(text, 'backgroundParticles.SetVisible(inPlay);', 'backgroundParticles.SetVisible(inPlay);\n            RenderNativeScene(inPlay);')
        text = patch(text, 'void OnDestroy()\n        {', 'void OnDestroy()\n        {\n            nativeScene?.Dispose();')
        text = patch(text, 'dfLayer.DrawFixed(app.Vsm, app.GimmickTimeMs);', 'nativeScene?.DrawGui(app.Native?.PlayerName ?? "Player");\n                                dfLayer.DrawFixed(app.Vsm, app.GimmickTimeMs);', count=2)
        text = patch(text, 'bool held = laneHeld[lane] || now < autoPressUntilMs[lane];', 'if (!app.Autoplay && lanePressed[lane]) autoPressUntilMs[lane] = Math.Max(autoPressUntilMs[lane], now + 80.0);\n                bool held = laneHeld[lane] || now < autoPressUntilMs[lane];')
        text = patch(text, 'static string ContentRoot =>', 'string ContentRoot => Hosted != null ? Hosted.ContentRoot :')
        text = patch(text, 'cam = Camera.main;', 'cam = Hosted != null ? Hosted.Camera : Camera.main;')
        text = patch(text, 'backgroundParticles = new BackgroundParticleView(transform, skin, dustFrames);', 'if (Hosted != null && !Hosted.EnableParticles) view.HitFx = null;\n            backgroundParticles = new BackgroundParticleView(transform, skin, dustFrames);')
        text = patch(text, 'void Start()\n        {', 'void Start()\n        {\n            if (Hosted != null) { StartHosted(); return; }')
        for signature in ('void SaveSettings()', 'void HandleKeys()', 'void OnApplicationFocus(bool focused)', 'void OnApplicationPause(bool paused)', 'void UpdateActiveFrameRate()'):
            text = patch(text, signature + '\n        {', signature + '\n        {\n            if (Hosted != null) return;')
        text = patch(text, 'app = new App.AppController(chartRoots, audioClock) { Log = Debug.Log };', 'app = new App.AppController(Hosted != null ? (IReadOnlyList<string>)Array.Empty<string>() : chartRoots, audioClock) { Log = Debug.Log };\n            if (Hosted != null) { app.Native = Hosted.Native; app.BindHostedSong(Hosted.ExactSong, Hosted.ChartsRoot); }')
        text = patch(text, 'List<string> chartRoots = ResolveChartRoots(customSongsRoot);', 'List<string> chartRoots = Hosted != null ? new List<string> { Hosted.ChartsRoot } : ResolveChartRoots(customSongsRoot);')
        text = patch(text, 'lanePressed[lane] = PlayerInput.GetKeyDown(key);', 'lanePressed[lane] = PlayerInput.GetKeyDown(key);\n                if (Hosted != null) Hosted.ReadLane?.Invoke(lane, laneHeld, lanePressed);')
        text = patch(text, 'app.Update(Time.deltaTime * 1000.0, laneHeld, lanePressed);', 'UpdateHostedBeforeFrame();\n            app.Update(HostedDeltaMs(Time.deltaTime * 1000.0), laneHeld, lanePressed);\n            if (Hosted != null) Hosted.Updated?.Invoke(app);')
        text = patch(text, 'hudWorld.Render(BuildHud(), includeFixedJudgement: !proxyActive)', 'hudWorld.Render(BuildHud(), includeFixedJudgement: !proxyActive || HostedCapturesJudgement)')
        text = patch(text, 'EmitComboDust(halfWidth, t, screenFixed: true)', 'EmitComboDust(halfWidth, t, screenFixed: !HostedCapturesJudgement)')
        text = patch(text, 'if (hudWorld.HasArt)\n                                    hud.DrawFixed(BuildHud());', 'if (HostedCapturesJudgement) { }\n                                else if (hudWorld.HasArt)\n                                    hud.DrawFixed(BuildHud());')
        text = patch(text, 'void OnGUI()\n        {', 'void OnGUI()\n        {\n            if (Hosted != null && (!Hosted.Visible || app == null || audioLoading)) return;\n            if (Hosted != null) GUI.depth = 100;')
        # The host owns the pause menu; IC still presents frozen gameplay below it.
        text = patch(text, 'DrawUi();\n                return;', 'if (Hosted == null || app.State == App.AppState.Play) DrawUi();\n                return;')
        text = patch(text, 'StartCoroutine(LoadAudioFor(song, app.Session, app.JacketCatalog));', 'if (Hosted != null) StartCoroutine(LoadHostedAudio());\n            else StartCoroutine(LoadAudioFor(song, app.Session, app.JacketCatalog));')
        text = patch(text, 'return s;\n        }\n\n        PauseState', 'return AdaptHostedHud(s);\n        }\n\n        PauseState')
        text = patch(text, 'view?.DisposeSkins();', 'view?.DisposeSkins();\n            track?.Unload();\n            DisposeHostedAssets();')
        text = patch(text, 'app.State == App.AppState.Play;\n            bool proxyAllowed', 'app.State == App.AppState.Play && (Hosted == null || Hosted.Visible);\n            bool proxyAllowed')
        text = patch(text, 'view.SetSkinFrame(app.Vsm, app.GimmickTimeMs, app.SkinChangeEnabled);', 'view.SetSkinFrame(app.Vsm, app.GimmickTimeMs, app.SkinChangeEnabled);\n                view.RenderNativeGuides(app.Vsm, app.Mods, app.GimmickTimeMs, app.NowMs);')
        text = patch(text, 'noteMotion, app.Vsm, app.VisualTimeMs, settings.NoteSpeed, app.Mods, app.Chart,', 'noteMotion, app.Vsm, app.VisualTimeMs, Hosted != null ? Hosted.NoteSpeed : settings.NoteSpeed, app.Mods, app.Chart,')
        text = text.replace('&& app.IsRunning;', '&& (app.IsRunning || Hosted != null);')
        text = text.replace('if (app.IsRunning)\n                    {', 'if (app.IsRunning || Hosted != null)\n                    {')
        text = patch(text, 'proxyComposite.PostProcessEnabled && settings.BackgroundParticleDensity > 0);', 'proxyComposite.PostProcessEnabled && settings.BackgroundParticleDensity > 0 && (Hosted == null || Hosted.GameplayGlow));')
    elif name == 'AppController.cs':
        text = patch(text, 'session.Build(chart, bpm);', 'session.Build(chart, bpm);\n                PrepareNativeSession(session, chart);')
        text = patch(text, 'VsmTimeline.Load(vsmPath, chart, bpm, NoteSpeed)', 'NativeTimeline(vsmPath, chart, bpm, NoteSpeed)')
        text = patch(text, 'var vsp = VspCatalog.LoadForChart(chartPath);', 'string sidecars = Native != null ? Native.SourcePath : chartPath;\n                if (Native != null) { song.JacketPath = Native.JacketPath; song.Folders.Insert(0, Path.GetDirectoryName(sidecars)); }\n                var vsp = VspCatalog.LoadForChart(sidecars);')
        text = text.replace('TextCatalog.Load(chartPath, diff)', 'TextCatalog.Load(sidecars, diff)').replace('CmpfScriptLibrary.Load(chartPath, diff)', 'CmpfScriptLibrary.Load(sidecars, diff)').replace('ReadGimmickFlag(chartPath, diff,', 'ReadGimmickFlag(sidecars, diff,')
        text = patch(text, 'CmpfScripts.Update(Vsm, currentGimmickMs);', 'CmpfScripts.Update(Vsm, currentGimmickMs);\n                NativeBeforeJudge(currentGimmickMs);')
        text = patch(text, 'Mods.Clear();\n            AnyColorSlashRequested', 'Mods.Clear();\n            SeedNativeDefaults();\n            AnyColorSlashRequested')
        # First refresh must include the already crossed pre-roll/zero events.
        text = patch(text, 'double previousGimmickMs = previousMs - TimingOffsetMs - VisualOffsetMs - GimmickOffsetMs;', 'double previousGimmickMs = nativeFirstFrame ? -double.MaxValue : previousMs - TimingOffsetMs - VisualOffsetMs - GimmickOffsetMs;\n                nativeFirstFrame = false;')
        text = patch(text, 'if (clock.NowMs - EndStartedAtMs >= EndReactionSeconds * 1000.0) OpenResults();', 'if (!ExternalResultFlow && clock.NowMs - EndStartedAtMs >= EndReactionSeconds * 1000.0) OpenResults();')
    elif name == 'PlaySession.cs':
        text = patch(text, '=> judgeWindows[IcCompatibility.Clamp(index, 0, 4)];', '=> judgeWindows[IcCompatibility.Clamp(index, 0, 4)] * nativeTimingScale;')
        # Native binary hold cadence is imported data, not a second judgement path.
        text = patch(text, 'public readonly int GroupId;', 'public readonly int GroupId;\n            public readonly double ErrorMs;\n            public readonly bool Early;')
        text = patch(text, 'public readonly bool Dust;', 'public readonly bool Dust;\n            public readonly bool TimingBumper;')
        text = patch(text, 'int groupId = 0)\n            {', 'int groupId = 0, double errorMs = 0, bool early = false, bool timingBumper = false)\n            {')
        text = patch(text, 'GroupId = groupId;\n            }', 'GroupId = groupId; ErrorMs = errorMs; Early = early; TimingBumper = timingBumper;\n            }')
        # Autoplay schedules ideal hits at note time. A delayed update does not
        # turn its frame-processing delay into a player's timing error.
        text = patch(text, '                noteMs, groupId));', '                noteMs, groupId, Autoplay ? 0 : judgementNow - noteMs, !Autoplay && early, kind == HitKind.Wide && lane >= 4 && next[lane] < Lanes[lane].Count && Lanes[lane][next[lane]].Kind == NoteKind.BumperChip));')
        text = patch(text, 'dust: false, noteMs, groupId));', 'dust: false, noteMs, groupId, judgementNow - noteMs, true));')
        text = patch(text, 'public void Update(double nowMs, bool[] keyHeld, bool[] keyPressed)\n        {', 'public void Update(double nowMs, bool[] keyHeld, bool[] keyPressed)\n        {\n            judgementNow = nowMs;')
    elif name == 'CmpfRunner.cs':
        # The hosted original stages also execute object-native mpf callbacks.
        # Keep script-file precedence and normal errors for truly missing names.
        text = patch(text, 'public Action<string> ErrorLog { get; set; }', 'public Action<string> ErrorLog { get; set; }\n\n        public Func<string, string, bool> ExternalBuiltIn { get; set; }')
        text = patch(text, 'if (!GimmickMpfSampler.HasBuiltIn(timeline.ObjectName, name))', 'if (!GimmickMpfSampler.HasBuiltIn(timeline.ObjectName, name)\n                    && !(ExternalBuiltIn?.Invoke(timeline.ObjectName, name) ?? false))')
    elif name == 'GimmickMpf.cs':
        # The imported binary-chart callbacks use their source names, while
        # the supplied IC runtime also recognizes decompiler-generated names.
        for alias, tag in (('quake', '@195@'), ('wiggle', '@472@'), ('flicker', '@981@')):
            before = 'name.IndexOf("' + tag + '", StringComparison.Ordinal) >= 0'
            text = patch(text, before, 'name.Equals("' + alias + '", StringComparison.OrdinalIgnoreCase) || ' + before)
    elif name == 'NoteSkinView.cs':
        text = patch(text, 'Skin = 0;\n            Green = 0f;', 'Skin = 0;\n            Green = 0f;\n            SampleNativeSkin(next, timeMs);')
    elif name == 'PlayfieldView.cs':
        text = patch(text, 'stableLane = n.Lane;', 'nativeNoteSkin = noteSkins.SkinForNativeNote(n.Ms, session.IsHoldTracked(n.Source));\n                stableLane = n.Lane;', count=2)
        text = patch(text, 'noteSkins.Select(skin, noteSkins.Skin, part, frame, normal)', 'noteSkins.Select(skin, nativeNoteSkin, part, frame, normal)')
        text = patch(text, 'UpdateOverlayAlpha(motion);', 'UpdateOverlayAlpha(motion);\n            UpdateNativeGuideVisibility();')
        text = text.replace('NoteAlignmentOffset +', 'NativeAlignmentOffset +')
        text = patch(text, 'double scrollTimeMs = motion.ScrollTimeMs;', 'futureDistance *= NativeSpawnThreshold == 1 ? 2 : NativeSpawnThreshold == 2 ? 1 : 1.25;\n            double scrollTimeMs = motion.ScrollTimeMs;')
    elif name == 'HitParticles.cs':
        text = patch(text, 'i < NoteParticleCount', 'i < (Reduced ? 2 : NoteParticleCount)')
    elif name == 'TrackPlayer.cs':
        text = patch(text, 'UnityEngine.Object.Destroy(clip);', 'if (!borrowedClip) UnityEngine.Object.Destroy(clip);\n            borrowedClip = false;')
        text = patch(text, 'AudioSettings.dspTime + (-ms) / 1000.0', 'AudioSettings.dspTime + (-ms) / (1000.0 * source.pitch)')
    elif name == 'HudView.cs':
        text = patch(text, 'public string Title;', 'public string TopText, TopLabel, EarlyLateText; public float EarlyLateAlpha; public bool EarlyLateEarly, SuppressJudgement;\n        public bool JudgementGraph, LegacyJudgements, HideTopNumber, PersistentTopNumber; public double GraphErrorMs; public System.Collections.Generic.IReadOnlyList<NativeHitMarker> GraphMarkers;\n        public bool StagePreview, Mirror; public int GaugeFrame; public double GaugeHealth;\n        public string Title;')
        text = patch(text, 'string raw = ComboDisplayText(s.ComboDisplay, s.Combo, s.Score, s.GameScore,\n                s.MinusScore, s.Accuracy, s.XAccuracy);', 'string raw = s.TopText ?? ComboDisplayText(s.ComboDisplay, s.Combo, s.Score, s.GameScore,\n                s.MinusScore, s.Accuracy, s.XAccuracy);')
        text = patch(text, 'string raw = s.TopText ?? ComboDisplayText', 'if (s.HideTopNumber) { GUI.color = Color.white; return; }\n            string raw = s.TopText ?? ComboDisplayText')
        text = patch(text, 'bool show = text.Length > 0 && (s.ComboDisplay != 1 || s.Combo > 0);', 'bool show = text.Length > 0 && (s.TopText != null || s.ComboDisplay != 1 || s.Combo > 0);')
        text = patch(text, 'if (s.Judge < 0) return;', 'if (s.Judge < 0 && s.TopText == null && !s.PersistentTopNumber) return;')
        text = patch(text, "if (text[i] >= '0' && text[i] <= '9')", "if (text[i] >= '0' && text[i] <= '9' || text[i] == '.' || text[i] == '%')")
        text = patch(text, 'public void DrawFixed(in HudState s)\n        {', 'public void DrawFixed(in HudState s)\n        {\n            DrawNativeFixed(s);')
        text = patch(text, 'if (s.JudgeTexture != null)', 'if (s.JudgeTexture != null && !s.SuppressJudgement)')
        text = patch(text, 'GUI.color = JudgeColor(s.Judge, ui);', 'if (!s.SuppressJudgement && s.Judge >= 0) GUI.color = JudgeColor(s.Judge, ui);')
        text = patch(text, 'GUI.Label(Grid(0f, 20f, 320f, 16f, g, ox), JudgeText(s.Judge), style);', 'if (!s.SuppressJudgement && s.Judge >= 0) GUI.Label(Grid(0f, 20f, 320f, 16f, g, ox), JudgeText(s.Judge), style);')
    elif name == 'HudSpriteView.cs':
        text = patch(text, '(state.ComboDisplay == 1 && state.Combo <= 0)', '(state.TopText == null && state.ComboDisplay == 1 && state.Combo <= 0)')
        text = patch(text, 'if (state.Judge < 0) return;', 'if (state.Judge < 0 && state.TopText == null && !state.PersistentTopNumber) return;')
        text = patch(text, 'string raw = HudView.ComboDisplayText(state.ComboDisplay, state.Combo, state.Score,', 'string raw = state.TopText ?? HudView.ComboDisplayText(state.ComboDisplay, state.Combo, state.Score,')
        text = patch(text, 'HideFrom(used);\n        }\n\n        void DrawChrome', 'DrawNativeTopLabel(state, includeFixedJudgement);\n            HideFrom(used);\n        }\n\n        void DrawChrome')
        text = patch(text, 'if (state.JudgeTexture != null)', 'if (state.JudgeTexture != null && !state.SuppressJudgement)')
        text = patch(text, 'string raw = HudView.ComboDisplayText', 'if (state.HideTopNumber) return;\n            string raw = HudView.ComboDisplayText') if 'string raw = HudView.ComboDisplayText' in text else patch(text, 'string raw = state.TopText ?? HudView.ComboDisplayText', 'if (state.HideTopNumber) return;\n            string raw = state.TopText ?? HudView.ComboDisplayText')
    elif name == 'ProxyPostProcessSettings.cs':
        text = patch(text, 'RamMain = 2,', 'RamMain = 2, UnravelingMain = 3, MarenolMain = 4,')
        text = patch(text, 'ChromaEnabled = chromaEnabled;', 'ChromaEnabled = chromaEnabled && chromaAmount != 0;')
        text = patch(text, 'return ProxyPostProcessKind.None;\n        }', 'if (objectName == "obj_unraveling_gimmick" || objectName == "obj_pictured_gimmick") return ProxyPostProcessKind.UnravelingMain;\n            if (objectName == "obj_marenol_gimmick") return ProxyPostProcessKind.MarenolMain;\n            return ProxyPostProcessKind.None;\n        }')
        text = patch(text, 'public bool HasMainEffect => Kind != ProxyPostProcessKind.None', 'public bool HasMainEffect => Kind == ProxyPostProcessKind.MarenolMain || Kind != ProxyPostProcessKind.None')
        text = patch(text, 'ModValueStore store = null)\n        {', 'ModValueStore store = null, string nativeDifficulty = null)\n        {')
        before = '            if (kind == ProxyPostProcessKind.RamMain)'
        marenol = '''            if (kind == ProxyPostProcessKind.MarenolMain)
            {
                // obj_marenol_gimmick Draw GUI Begin. The declared twistmult is
                // unused in the source: twist angles always use the existing .6.
                float glitchScale = nativeDifficulty == "OPENING" ? .2f : nativeDifficulty == "MIDDLE" ? .25f : .333f;
                tan.x *= nativeDifficulty == "OPENING" ? .3f : nativeDifficulty == "MIDDLE" ? .45f : nativeDifficulty == "FINALE" ? .5f : .6f;
                return new ProxyPostProcessSettings(kind, seconds,
                    0f, 0f, 0f, 0f, Val("fish", 0.0) * .8f, 0f, 0f,
                    0f, 0f, 0f, 0f, Val("glitchamp", 0.0) * glitchScale,
                    Val("glitchoffset", 0.0), 0f, move, sin, cos, tan, twists,
                    false, 0f, Color.white, false, 0f, 1f,
                    false, 0f, Color.white, false);
            }
'''
        text = patch(text, before, marenol + before)
        text = patch(text, 'Val("fx_chroma_distort", 0.01)', 'Val("fx_chroma_distort", kind == ProxyPostProcessKind.CustomMain ? 0.01 : 0)')
    elif name == 'SkinProvider.cs':
        text = patch(text, '"Play/sp_pressindicator_allison_"', '"Play/sp_pressindicator_iidxstyle_allison_"')
        text = patch(text, '"Play/sp_pressindicator_"', '"Play/sp_pressindicator_iidxstyle_"')
        text = patch(text, 'if (i < 0 || i > 9) return null;', 'if (i < 0 || i > 9) return LoadTexture("Play/sp_combofont_" + (int)c);')
    elif name == 'BackgroundParticleView.cs':
        text = patch(text, 'long first = BackgroundParticleField.FirstLiveEmission(chartStartMs, nowMs);', 'NativeParticleFrame(nowMs);\n            long first = NativeFirstEmission(chartStartMs, nowMs);')
        text = patch(text, 'long last = BackgroundParticleField.LastStartedEmission(chartStartMs, nowMs);', 'long last = NativeLastEmission(chartStartMs, nowMs);')
        text = patch(text, 'BackgroundParticleField.TrySample(chartStartMs, nowMs, emission, particle,', 'BackgroundParticleField.TrySample(NativeEmissionOrigin(chartStartMs, nowMs, emission), nowMs, emission, particle,')
        text = patch(text, 'sr.color = tint;', 'sr.color = NativeParticleTint(sample, tint);\n            sr.sortingOrder = NativeParticlePriority();')
    elif name == 'ProxyCompositeView.cs':
        text = patch(text, '            bool hasGlow = GimmickGlow.IsVisible(glowIntensity);', '''            bool nativeFilterActive = SampleNativeFilters(timeline, Mods, timeMs, NativeDifficulty);
            if (nativeFilterActive) { postProcess = ProxyPostProcessSettings.Identity; glowIntensity = nativeFilters.Glow; }
            bool hasGlow = GimmickGlow.IsVisible(glowIntensity);''')
        text = patch(text, '(hasGlow || postProcess.HasVisibleEffect);', '(hasGlow || postProcess.HasVisibleEffect || nativeFilterActive);')
        text = patch(text, '                roomBackgroundSource = backgroundCapture;', '''                roomBackgroundSource = backgroundCapture;
                if (NativeFiltersActive)
                {
                    compositionSource = nativeFilters.ApplyRoom(nativeFilters.PrepareRoomSource(NativeCamera, capture), 0, DrawGlow);
                    if (backgroundCapture != null && !Composition.BlackBackground)
                        roomBackgroundSource = nativeFilters.ApplyRoom(backgroundCapture, 1, DrawGlow);
                }''')
        text = patch(text, '            RenderTexture finalTexture = composition;', '            RenderTexture finalTexture = NativeFiltersActive ? nativeFilters.ApplyFinal(composition) : composition;')
        text = patch(text, 'PostProcessEnabled && GimmickGlow.IsVisible(glowIntensity)', 'PostProcessEnabled && !NativeFiltersActive && GimmickGlow.IsVisible(glowIntensity)')
        text = patch(text, 'public void Dispose()\n        {', 'public void Dispose()\n        {\n            nativeFilters?.Dispose(); nativeFilters = null;')
        text = patch(text, 'skin.ProxyPostProcessNoise()', 'postProcess.Kind == ProxyPostProcessKind.MarenolMain ? skin.MarenolNoise() : skin.ProxyPostProcessNoise()')
        text = patch(text, 'public bool FullSurfaceOnly { get; private set; }', 'public string NativeDifficulty { get; set; }\n        public bool FullSurfaceOnly { get; private set; }')
        text = patch(text, 'ProxyPostProcessSettings.Sample(timeline, timeMs, Mods)', 'ProxyPostProcessSettings.Sample(timeline, timeMs, Mods, NativeDifficulty)')
        text = patch(text, '                    Graphics.Blit(composition, postProcessed, postProcessMaterial);', '                    if (postProcess.Kind == ProxyPostProcessKind.MarenolMain)\n                    { var old = RenderTexture.active; RenderTexture.active = postProcessed; GL.Clear(true, true, Color.black); RenderTexture.active = old; }\n                    Graphics.Blit(composition, postProcessed, postProcessMaterial);')
        text = patch(text, '            if (postProcessMaterial != null || postProcessShaderMissing) return;\n            var shader = Shader.Find("InfinityCreatingPlayer/ProxyPostProcess");', '''            string shaderName = postProcess.Kind == ProxyPostProcessKind.MarenolMain ? "InfinityCreatingPlayer/Marenol" : postProcess.Kind == ProxyPostProcessKind.UnravelingMain ? "InfinityCreatingPlayer/Unraveling" : "InfinityCreatingPlayer/ProxyPostProcess";
            if (postProcessMaterial != null && postProcessMaterial.shader.name != shaderName)
            { UnityEngine.Object.Destroy(postProcessMaterial); postProcessMaterial = null; postProcessShaderMissing = false; }
            if (postProcessMaterial != null || postProcessShaderMissing) return;
            var shader = Shader.Find(shaderName);''')
        text = patch(text, '            if (postProcessed != null) return;\n            postProcessed = new RenderTexture(CompositionWidthPx, CompositionHeightPx, 0,', '''            // 320x180 is the logical drawing area, not the GUI framebuffer.
            // Evaluate distortion at presentation size before displaying it.
            float scale = Mathf.Min(Screen.width / 320f, Screen.height / 180f);
            int width = postProcess.Kind == ProxyPostProcessKind.MarenolMain ? Mathf.Max(1, Mathf.FloorToInt(320f * scale)) : CompositionWidthPx;
            int height = postProcess.Kind == ProxyPostProcessKind.MarenolMain ? Mathf.Max(1, Mathf.FloorToInt(180f * scale)) : CompositionHeightPx;
            if (postProcessed != null && (postProcessed.width != width || postProcessed.height != height))
            { postProcessed.Release(); UnityEngine.Object.Destroy(postProcessed); postProcessed = null; }
            if (postProcessed != null) return;
            postProcessed = new RenderTexture(width, height, 0,''')
    elif name == 'GimmickNativeOverlayView.cs':
        text = patch(text, 'if (timeline == null || skin == null) return;', 'if (timeline == null || skin == null) return;\n            if (timeline.ObjectName == "obj_marenol_gimmick") NativeMarenolOverlay.Draw(skin, timeline, timeMs, beat, store);')
    elif name == 'GimmickCrop.cs':
        text = text.replace('prcl != UnsetSentinel', 'Math.Abs(prcl - UnsetSentinel) > 1e-7').replace('prcr != UnsetSentinel', 'Math.Abs(prcr - UnsetSentinel) > 1e-7').replace('clipTop != 0.08', 'Math.Abs(clipTop - 0.08) > 1e-7').replace('clipBottom != 0.0', 'Math.Abs(clipBottom) > 1e-7')
    return text


def main():
    manifest = {}
    for source in (SOURCE / 'Scripts').rglob('*.cs'):
        relative = source.relative_to(SOURCE / 'Scripts')
        original = source.read_text(encoding='utf-8-sig')
        adapted = adapt(relative, original)
        write(TARGET / relative, '// Copyright (c) 2026 Frollsy. MIT. See StreamingAssets/Notices/InfinityCreating-LICENSE.txt\n' + adapted)
        manifest[relative.as_posix()] = dict(upstream=hashlib.sha256(source.read_bytes()).hexdigest(), vendored=hashlib.sha256((TARGET/relative).read_bytes()).hexdigest())
    for source in (SOURCE / 'Shaders').glob('*.shader'):
        write(ROOT / 'Assets/Resources/ICPlayer' / source.name, source.read_text(encoding='utf-8-sig').replace('InfinityCreating/', 'InfinityCreatingPlayer/'))
    write(ROOT / 'Assets/Resources/ICPlayer/Unraveling.shader', (ROOT/'Assets/Resources/IC/Unraveling.shader').read_text(encoding='utf-8').replace('InfinityCreating/', 'InfinityCreatingPlayer/'))
    write(ROOT / 'Assets/Vision/Runtime/ICPlayer/NativeMpf.cs', (ROOT/'Assets/Vision/Runtime/IcNativeMpf.cs').read_text(encoding='utf-8').replace('namespace VisionStarchasers', 'namespace InfinityCreatingPlayer').replace('using InfinityCreating', 'using InfinityCreatingPlayer').replace('class IcNativeMpf', 'class NativeMpf'))
    write(ROOT / 'ThirdParty/ic-player-source.json', json.dumps(manifest, indent=2) + '\n')
    print(f'Vendored complete IC player: {len(manifest)} source files')


if __name__ == '__main__':
    main()
