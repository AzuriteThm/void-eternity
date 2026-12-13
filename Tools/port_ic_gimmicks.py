"""Vendor the local IC gimmick implementation, with explicit Unity profile adapters."""
from pathlib import Path
import re
import uuid

ROOT=Path(__file__).resolve().parents[1]
SOURCE=ROOT/'ThirdParty/infinity-creating/Assets/Scripts'
TARGET=ROOT/'Assets/Vision/Runtime/IC'

def compatible(text):
    text=text.replace('double.IsFinite(', 'IcCompatibility.Finite(').replace('float.IsFinite(', 'IcCompatibility.Finite(')
    text=text.replace('Math.Clamp(', 'IcCompatibility.Clamp(')
    return '// Copyright (c) 2026 Frollsy. MIT. See StreamingAssets/Notices/InfinityCreating-LICENSE.txt\n// Adapted for the void/eternity Unity runtime; original gameplay code retained.\n'+text

def write(path,text):
    # Existing files include the renderer/input adapters maintained in this
    # repository. This bootstrap must never replace those local adaptations.
    if path.exists():return
    path.parent.mkdir(parents=True,exist_ok=True);path.write_text(text,encoding='utf-8')
    meta=Path(str(path)+'.meta')
    if not meta.exists():meta.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\n',encoding='utf-8')

def main():
    names=['DistortedFateGimmick','FireworkGimmick','GimmickChecker','GimmickCrop','GimmickEndBlip','GimmickGlow',
        'GimmickMask','GimmickMpf','GimmickProjection','GimmickProxy','GimmickRecolor','GimmickResolution',
        'GimmickScreenCover','GimmickSine','ImageMotion','JumptoBeatGimmick','ModDefaults','PlauditeBurstGimmick',
        'PlaySpeedGimmick','ProxyCompositionState','ProxyPostProcessSettings','SideThingGimmick','SlashGimmick','StarGimmick']
    files=[SOURCE/'Play'/(n+'.cs') for n in names]+list((SOURCE/'Play/Cmpf').glob('*.cs'))
    files += [SOURCE/'Chart/BackgroundJacketCatalog.cs']
    for path in files:
        dest=TARGET/('Cmpf/'+path.name if path.parent.name=='Cmpf' else path.name)
        text=compatible(path.read_text(encoding='utf-8-sig'))
        if path.stem=='GimmickProxy':text=text[:text.index('    /// <summary>Factory defaults')]+'}\n'
        write(dest,text)
    views=['GimmickLayer','ProxyCompositeView','GimmickCheckerLayer','GimmickDfLayer','GimmickFireworkLayer',
        'GimmickImageView','GimmickNativeOverlayView','GimmickPlauditeBurstLayer','GimmickSideThingLayer',
        'GimmickSlashLayer','GimmickStarLayer','RenderPriority','SkinProvider','TextLayer','BitmapFont','NoteSkinView','BackgroundParticleView']
    for name in views:
        text=compatible((SOURCE/'View'/(name+'.cs')).read_text(encoding='utf-8-sig'))
        if name=='SkinProvider':
            text=text.replace("relativePath.Replace('/', Path.DirectorySeparatorChar) + \".png\"",'"Art/" + Path.GetFileName(relativePath) + ".png"')
        if name=='BackgroundParticleView':text=text.replace('sr.gameObject.layer = ParticleGlowView.SourceLayer;','// The host renders particles into an explicit offscreen surface.')
        write(TARGET/'View'/(name+'.cs'),text)
    shaders=['ProxyMask','ProxyPostProcess','FxGlow','FxFilm','FxUnderwater','FxChromaDistort','RoomFilters','SlashInvert','VspSprite',
        'BackgroundJacketMask','BackgroundHeatHaze','NoteSkinBlend','ParticleGlowComposite']
    for name in shaders:
        path=ROOT/'ThirdParty/infinity-creating/Assets/Shaders'/(name+'.shader')
        write(ROOT/'Assets/Resources/IC'/path.name,path.read_text(encoding='utf-8-sig'))
    print('Imported',len(files)+len(views),'IC classes and',len(shaders),'shaders')

if __name__=='__main__':main()
