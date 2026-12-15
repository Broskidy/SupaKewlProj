# Shared by check.sh and sim.sh. Needs the .NET 8 SDK (sudo apt-get install -y dotnet-sdk-8.0).
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
CSC="$(ls /usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll 2>/dev/null | head -1)"
RT="$(ls -d /usr/lib/dotnet/shared/Microsoft.NETCore.App/8.* 2>/dev/null | head -1)"
if [ -z "$CSC" ] || [ -z "$RT" ]; then
  echo "The .NET 8 SDK is missing: sudo apt-get install -y dotnet-sdk-8.0" >&2
  exit 1
fi
REFS=""
for f in "$RT"/System*.dll "$RT"/mscorlib.dll "$RT"/netstandard.dll "$RT"/Microsoft.CSharp.dll; do
  [ -f "$f" ] && REFS="$REFS -r:$f"
done
# Everything Unity compiles for the game (runtime scripts + the stage data classes). The
# editor window is left out (it needs UnityEditor).
SRC="$(ls "$ROOT"/Assets/Scripts/*.cs "$ROOT"/Assets/OffbeatEditor/Data/*.cs "$HERE"/stubs/*.cs)"
NOWARN="CS0649,CS0169,CS0414,CS0219,CS0067,CS0168,CS1591,CS0108,CS0618,CS8632"
