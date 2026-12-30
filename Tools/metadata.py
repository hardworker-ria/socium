"""Generate missing importer metadata without changing existing Unity GUIDs."""
from pathlib import Path
from hashlib import md5
import json

root = Path(__file__).resolve().parents[1]
assets = root / 'Assets'
src = assets / 'Socium'
refs = {
    'Core': [],
    'Content': ['Core'],
    'Simulation': ['Core','Content'],
    'Persistence': ['Core','Simulation'],
    'Networking': ['Core','Simulation','Persistence'],
    'Presentation': ['Core','Simulation','Content','Persistence','Networking'],
    'Unity': ['Core','Presentation','Simulation','Content','Networking'],
    'Editor': ['Unity','Presentation','Core'],
    'Tests/EditMode': ['Core','Content','Simulation','Persistence','Presentation'],
    'Tests/PlayMode': ['Unity','Presentation','Core','Simulation'],
}
for sub, deps in refs.items():
    name='Socium.'+sub.replace('/','.')
    info={'name':name,'rootNamespace':'Socium',
          'references':['Socium.'+d for d in deps]}
    if sub=='Editor':
        info['references'].extend(['Unity.RenderPipelines.Universal.Runtime','Unity.RenderPipelines.Core.Runtime'])
    if sub=='Editor' or sub=='Tests/EditMode': info['includePlatforms']=['Editor']
    if sub in ('Core','Simulation','Persistence','Networking','Presentation','Content'): info['noEngineReferences']=True
    if sub.startswith('Tests/'):
        info.update(optionalUnityReferences=['TestAssemblies'],autoReferenced=False,defineConstraints=['UNITY_INCLUDE_TESTS'])
    path=src/sub/(name+'.asmdef')
    if not path.exists(): path.write_text(json.dumps(info,indent=2)+'\n')

def meta(p):
    m=Path(str(p)+'.meta')
    if not m.exists():
        uid=md5(('SOCIUM/'+p.relative_to(root).as_posix()).encode()).hexdigest()
        header='fileFormatVersion: 2\nguid: '+uid+'\n'
        options=''
        importer={'.png':'TextureImporter','.cs':'MonoImporter','.asmdef':'AssemblyDefinitionImporter','.bytes':'TextScriptImporter',
                  '.wav':'AudioImporter','.xml':'TextScriptImporter','.shader':'ShaderImporter','.ttf':'TrueTypeFontImporter'}.get(p.suffix,'DefaultImporter')
        if p.is_dir(): header+='folderAsset: yes\n'
        if importer=='TextureImporter': options='  serializedVersion: 12\n  nPOTScale: 0\n  mipmaps:\n    enableMipMap: 1\n  maxTextureSize: 1024\n  textureType: 0\n'
        if importer=='MonoImporter': options='  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n'
        if importer=='AudioImporter': options='  serializedVersion: 7\n  defaultSettings:\n    serializedVersion: 2\n    loadType: 0\n    sampleRateSetting: 0\n    sampleRateOverride: 32000\n    compressionFormat: 0\n    quality: 1\n    conversionMode: 0\n    preloadAudioData: 1\n  platformSettingOverrides: {}\n  forceToMono: 1\n  normalize: 0\n  loadInBackground: 0\n  ambisonic: 0\n  3D: 0\n'
        if importer=='TrueTypeFontImporter': options='  serializedVersion: 4\n  fontSize: 16\n  includeFontData: 1\n  characterSpacing: 0\n  characterPadding: 1\n  characterSet: 0\n  fontNames: []\n  fallbackFontReferences: []\n  customCharacters: \n  fontRenderingMode: 0\n  ascentCalculationMode: 1\n  useLegacyBoundsCalculation: 0\n  shouldRoundAdvanceValue: 1\n'
        m.write_text(''.join(line.rstrip()+'\n' for line in (header+importer+':\n  externalObjects: {}\n'+options+'  userData:\n  assetBundleName:\n  assetBundleVariant:\n').splitlines()))
    return next(x.split()[1] for x in m.read_text().splitlines() if x.startswith('guid:'))

if __name__ == '__main__':
    seen=set()
    for path in sorted(assets.rglob('*')):
        if path.suffix=='.meta': continue
        key=meta(path)
        assert key not in seen, path
        seen.add(key)
    print(len(seen),'Unity GUIDs')
