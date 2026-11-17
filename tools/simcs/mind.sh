#!/bin/zsh
# The mind's targets on both maps, one line a map (PLAN §12.73): from `muddle`, turned about, crossed a squadmate, stood
# on a friend, bunched, order changes and new places to be; from `brain`, round and back, full turns, squads to and fro,
# not fighting, out of place, strung out and men killed.
#
#   tools/simcs/mind.sh 36 mind                         the flags up to shootdown (the form §12.69-§12.71 measured in)
#   tools/simcs/mind.sh 36 strike soldiering mind       with the game's last two rules as well
#   GAME=1 TICKS=4800 tools/simcs/mind.sh 144 mind      as the game plays it: scenario=firebase and scenario=rice-fields
#   tools/simcs/mind.sh 36                              the same without the mind: the six rules it replaces
#   DLL=/elsewhere/simcs.dll tools/simcs/mind.sh ...    another build of simcs, to set one change against another
#
# Rice Fields is measured with `water heights map=ricefields` added to the flags.
set -u
here="${0:A:h}"
DOTNET="${DOTNET:-/Applications/Unity/Hub/Editor/6000.6.3f1/Unity.app/Contents/Resources/Scripting/DotNetSdk/dotnet}"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
if [[ -z "${DLL:-}" ]]; then
  "$DOTNET" build "$here/SimCs.csproj" -c Release -v quiet -nologo -clp:NoSummary 1>&2
  DLL="$here/bin/Release/net8.0/simcs.dll"
fi
n=$1; shift
B="frag smoke drill fieldcraft arms senses gunnery ammo tactics fortune firecontrol ballistics vantage commander cohesion bearing inbound map emplace satchel destruction shootdown"
tmp=$(mktemp -d)
for which in firebase rice-fields; do
  if [[ ${GAME:-0} == 1 ]]; then F="scenario=$which"
  elif [[ $which == firebase ]]; then F="$B"
  else F="$B water heights map=ricefields"; fi
  "$DOTNET" "$DLL" muddle 3 ${TICKS:-2400} $n ${=F} "$@" > $tmp/$which.mud &
  "$DOTNET" "$DLL" brain 3 ${TICKS:-2400} $n ${=F} "$@" > $tmp/$which.brain &
done
wait
for which in firebase rice-fields; do
  mud=$tmp/$which.mud; br=$tmp/$which.brain
  turned=$(grep "^  turned about " $mud | awk '{print $3}')
  crossed=$(grep "^  crossed a squadmate" $mud | awk '{print $4}')
  onto=$(grep "^  stood on a friend" $mud | awk '{print $5}')
  bunched=$(grep "^  bunched" $mud | awk '{print $2}')
  orders=$(grep "^  a squad, a minute" $mud | sed -E 's/.*order changes ([0-9.]+).*/\1/')
  newp=$(grep "^  a squad, a minute" $mud | grep -o "new places to be [0-9.]*" | awk '{print $5}')
  rb=$(grep "^  round and back" $br | awk '{print $4}')
  ft=$(grep "^  full turn" $br | awk '{print $3}')
  tf=$(grep "^  squads to and fro" $br | awk '{print $5}')
  nf=$(grep "^  not fighting" $br | sed -E 's/.*\(([0-9]+%)\).*/\1/')
  op=$(grep "^  out of place" $br | sed -E 's/.*\(([0-9]+%) of all\).*/\1/')
  so=$(grep "^  strung out" $br | sed -E 's/.*\(([0-9]+%) of all\).*/\1/')
  killed=$(grep "^  men killed" $br | awk '{print $3}' | tr -d ',')
  printf "%-11s turned %5s crossed %4s on a friend %4s bunched %4s orders %4s new places %4s | round and back %4s full turn %4s to and fro %4s not fighting %4s out of place %4s strung out %4s killed %4s\n" \
    $which "$turned" "$crossed" "$onto" "$bunched" "$orders" "${newp:--}" "$rb" "$ft" "$tf" "$nf" "$op" "$so" "$killed"
done
rm -rf $tmp
