#!/bin/sh
# Copies the simulation to $1/sys (as it is) and $1/det (with DetMath in place of the system's functions). The game isn't touched.
set -e
here=$(cd "$(dirname "$0")" && pwd); out=$1; mkdir -p "$out"
cp -R "$here/../../Assets/_Project/Scripts/Sim" "$out/sys"; cp -R "$out/sys" "$out/det"
find "$out/det" -name '*.cs' -exec perl -pi -e 's/\bMath\.(Sin|Cos|Tan|Atan2|Exp)\(/FootballGame.Sim.Core.DetMath.$1(/g; s/\bMath\.Pow\(2, /FootballGame.Sim.Core.DetMath.Exp2(/g; s/\bMath\.Log\(mt \/ mc, 2\)/FootballGame.Sim.Core.DetMath.Log2(mt \/ mc)/g' {} +
# .NET Framework (Unity's Mono, run by itself) has no double.IsFinite
find "$out" -name '*.cs' -exec perl -pi -e 's/double\.IsFinite\(([^()]*)\)/(($1) - ($1) == 0)/g' {} +
