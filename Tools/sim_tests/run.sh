#!/usr/bin/env bash
# Runs the football engine tests without Unity (.NET 8). See README.md.
#   run.sh            every part, side by side
#   run.sh balance    one part: league | balance | tackling | rest
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
out="${SIM_TESTS_OUT:-${TMPDIR:-/tmp}/fg_sim_tests}"
mkdir -p "$out"

# Two invite-code tests call Unity code; they run in Unity only.
unity_only='FullyQualifiedName!~PastingAnInviteFindsItsCode&FullyQualifiedName!~InternetAndWiFiCodesAreToldApart'
league='FullyQualifiedName~EveryTeamWinsAFairShare'
balance='FullyQualifiedName~HarderLevelsAreHarder|FullyQualifiedName~BalanceTests'
tackling='FullyQualifiedName~TackleTimingTests|FullyQualifiedName~LockstepTests'
# whatever the other parts don't name, so a new test can't be missed
rest='FullyQualifiedName!~EveryTeamWinsAFairShare&FullyQualifiedName!~HarderLevelsAreHarder&FullyQualifiedName!~BalanceTests&FullyQualifiedName!~TackleTimingTests&FullyQualifiedName!~LockstepTests'

build() {
  dotnet build "$here/sim_tests.csproj" -c Release -v q -nologo -o "$out/bin" "-p:BaseIntermediateOutputPath=$out/obj/"
}

part() {
  local name="$1" filter
  case "$name" in
    league) filter="$league" ;; balance) filter="$balance" ;; tackling) filter="$tackling" ;; rest) filter="$rest" ;;
    *) echo "unknown part: $name (league, balance, tackling, rest)" >&2; return 2 ;;
  esac
  mkdir -p "$out/$name"
  # each part has its own folder, because some tests write reports to Logs/
  (cd "$out/$name" && dotnet vstest "$out/bin/sim_tests.dll" "--TestCaseFilter:$unity_only&($filter)" \
    "--ResultsDirectory:$out/$name" "--logger:trx;LogFileName=results.trx" "--logger:console;verbosity=normal" \
    -- RunConfiguration.TreatNoTestsAsError=true)
}

build
if [ $# -gt 0 ]; then part "$1"; exit; fi

failed=0; pids=()
for p in league balance tackling rest; do part "$p" > "$out/$p.log" 2>&1 & pids+=("$p:$!"); done
for x in "${pids[@]}"; do
  p="${x%%:*}"
  if wait "${x##*:}"; then echo "ok      $p: $(grep -c '^  Passed ' "$out/$p.log" || true) passed"
  else failed=1; echo "FAILED  $p (full log: $out/$p.log)"; grep -A12 '^  Failed ' "$out/$p.log" || tail -20 "$out/$p.log"; fi
done
exit $failed
