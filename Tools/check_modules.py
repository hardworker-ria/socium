"""Compile each engine-free .asmdef against only its declared references."""
import json
import subprocess
from pathlib import Path
from xml.sax.saxutils import quoteattr

root=Path(__file__).resolve().parents[1]
output=root/'Artifacts'/'modules'
modules={}
for path in sorted((root/'Assets').rglob('*.asmdef')):
    info=json.loads(path.read_text())
    if not info.get('noEngineReferences'): continue
    name=info['name']
    modules[name]=info
    target=output/name
    target.mkdir(parents=True,exist_ok=True)
    inputs='\n'.join('    <Compile Include='+quoteattr(str(src))+'/>' for src in path.parent.glob('*.cs'))
    refs='\n'.join(f'    <ProjectReference Include="../{r}/{r}.csproj"/>' for r in info['references'])
    (target/f'{name}.csproj').write_text(f'''<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.1</TargetFramework>
    <LangVersion>9.0</LangVersion>
    <DisableTransitiveProjectReferences>true</DisableTransitiveProjectReferences>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
{inputs}
{refs}
  </ItemGroup>
</Project>''')
needed={r for m in modules.values() for r in m['references']}
assert needed.issubset(modules),needed-set(modules)
for module in sorted(set(modules)-needed):
    subprocess.run(['dotnet','build',str(output/module/f'{module}.csproj'),'-c','Release','-p:UseSharedCompilation=false'],check=True)
