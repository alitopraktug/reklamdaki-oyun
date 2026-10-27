#!/bin/bash
# Unity olmadan derleme ve başsız testler (Linux, internet: api.nuget.org ve github.com).
#   Tools/headless/run.sh            -> oyun kodunu derler + saf testleri çalıştırır
# Araçlar ilk seferde ~/.cache/ro-headless içine iner: .NET 8 çalışma zamanı, Roslyn,
# Unity 2021.3 başvuru kütüphaneleri (NuGet) ve uGUI 2018.4 kaynağı (derlenir).
# Not: Unity 6'ya özgü birkaç API 2021 kütüphanelerinde yok; editör betiklerindeki NamedBuildTarget/SetIcons hataları beklenir.
set -e
P=$(cd "$(dirname "$0")/../.." && pwd); T=$(cd "$(dirname "$0")" && pwd)
C=${RO_HEADLESS_CACHE:-$HOME/.cache/ro-headless}; mkdir -p $C/dl $C/x $C/out
nuget() { local id=$1 v=$2; [ -f $C/dl/$id.$v.nupkg ] || curl -sSL -o $C/dl/$id.$v.nupkg "https://api.nuget.org/v3-flatcontainer/$id/$v/$id.$v.nupkg"; mkdir -p $C/x/$id; [ -n "$(ls -A $C/x/$id)" ] || (cd $C/x/$id && unzip -qo $C/dl/$id.$v.nupkg); }
if [ ! -x $C/root/dotnet ]; then
  nuget microsoft.netcore.app.runtime.linux-x64 8.0.33; nuget runtime.linux-x64.microsoft.netcore.dotnethost 8.0.33
  nuget runtime.linux-x64.microsoft.netcore.dotnethostresolver 8.0.33; nuget microsoft.net.compilers.toolset 4.11.0
  nuget unityengine.modules 2021.3.33; nuget unity3d.sdk 2021.1.14.1
  R=$C/root; mkdir -p $R/host/fxr/8.0.33 $R/shared/Microsoft.NETCore.App/8.0.33
  cp $C/x/runtime.linux-x64.microsoft.netcore.dotnethost/runtimes/linux-x64/native/dotnet $R/; chmod +x $R/dotnet
  cp $C/x/runtime.linux-x64.microsoft.netcore.dotnethostresolver/runtimes/linux-x64/native/libhostfxr.so $R/host/fxr/8.0.33/
  RP=$C/x/microsoft.netcore.app.runtime.linux-x64/runtimes/linux-x64
  cp $RP/lib/net8.0/* $RP/native/* $R/shared/Microsoft.NETCore.App/8.0.33/
fi
export DOTNET_ROOT=$C/root
CSC="$C/root/dotnet $C/x/microsoft.net.compilers.toolset/tasks/netcore/bincore/csc.dll -nologo -nostdlib -noconfig -langversion:9"
RT=$C/root/shared/Microsoft.NETCore.App/8.0.33; U=$C/x/unityengine.modules/lib/netstandard2.0
NETREFS=$(ls $RT/*.dll | sed 's/^/-r:/' | tr '\n' ' ')
if [ ! -f $C/UnityEngine.UI.dll ]; then
  [ -d $C/ugui ] || git clone -q --depth 1 -b 2018.4 https://github.com/Unity-Technologies/uGUI.git $C/ugui
  cd $C/ugui/UnityEngine.UI
  sed -i 's/UnityEngineInternal.ScriptingUtils.CreateDelegate/System.Delegate.CreateDelegate/' UI/Core/Utility/ReflectionMethodsCache.cs
  sed -i -E 's/List<Vector2> m_Uv([0-3])S/List<Vector4> m_Uv\1S/; s/m_Uv([0-3])S = ListPool<Vector2>.Get\(\)/m_Uv\1S = ListPool<Vector4>.Get()/; s/ListPool<Vector2>.Release\(m_Uv([0-3])S\)/ListPool<Vector4>.Release(m_Uv\1S)/; s/m_Uv([0-3])S.AddRange\(m.uv([0-9]?)\)/m_Uv\1S.AddRange(System.Linq.Enumerable.Select(m.uv\2, v => (Vector4)v))/' UI/Core/Utility/VertexHelper.cs
  $CSC -unsafe -nowarn:CS0618,CS0612,CS0067,CS0414,CS0649,CS0169,CS0672 $NETREFS $(ls $U/*.dll | grep -v 'UnityEngine.dll$' | sed 's/^/-r:/' | tr '\n' ' ') -target:library -out:$C/UnityEngine.UI.dll $(find . -name "*.cs" | grep -v -i "/test")
fi
cd $P
echo "== oyun kodu derleniyor (Unity 2021.3 başvurularıyla)"
mkdir -p $C/out/san
python3 $T/sanitize.py Assets/Scripts/Core/Ads.cs $C/out/san/Ads.cs; python3 $T/sanitize.py Assets/Scripts/Core/Store.cs $C/out/san/Store.cs
$CSC -unsafe -nowarn:CS0618,CS0612,CS0414,CS0649,CS0169,CS0219 $NETREFS $(ls $U/*.dll | grep -v 'UnityEngine.dll$' | sed 's/^/-r:/' | tr '\n' ' ') -r:$C/UnityEngine.UI.dll -target:library -out:$C/out/game.dll \
  $(find Assets/Scripts -name "*.cs" | grep -v -E "Core/(Ads|Store)\.cs") $C/out/san/Ads.cs $C/out/san/Store.cs 2>&1 | grep error || echo "   0 hata"
echo "== başsız testler"
SR=$(grep -o "ShortReward = [0-9]*" Assets/Scripts/Games/AgeWar/AgeWarGame.cs | grep -o "[0-9]*"); LR=$(grep -o "LongReward = [0-9]*" Assets/Scripts/Games/AgeWar/AgeWarGame.cs | grep -o "[0-9]*")
echo "namespace RO.War { public static class AgeWarGame { public const int ShortReward = $SR, LongReward = $LR; } }" > $C/out/AgeWarGameStub.cs
G=Assets/Scripts/Games
run() { local cls=$1; shift; $CSC -nowarn:CS0414,CS0169,CS0649,CS0219 $NETREFS -target:exe -out:$C/out/$cls.dll $T/UnityStub.cs $T/Program.cs $C/out/AgeWarGameStub.cs "$@" Assets/Editor/$cls.cs >/dev/null || { echo "$cls: DERLENEMEDİ"; return; }
  echo '{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}' > $C/out/$cls.runtimeconfig.json
  $C/root/dotnet $C/out/$cls.dll $P/Assets/Resources $cls | grep -E "FAIL|VERIFY ALL OK|VERIFY FAILED" | sed "s/^/$cls: /"; }
run PinVerify $G/PinPull/PinSim.cs $G/PinPull/PinLevels.cs
run RunVerify $G/ArmyRun/RunSim.cs
run ShootVerify $G/GunRun/ShootSim.cs
run SortVerify $G/WaterSort/SortSim.cs
run AgeWarVerify $G/AgeWar/AgeWarSim.cs
run PartyVerify $G/Party/PartySim.cs $G/Party/CarSim.cs $G/Party/TabuSim.cs $G/Party/TabuWords.cs $G/Party/ZoneSims.cs $G/Party/PartyCatalog.cs
