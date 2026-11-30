#!/bin/zsh
# The security check of PLAN §12.28, as a command instead of a page of them, so a release can be held to it
# again (§12.80, Day 7). What a demo put up in a hurry usually gets wrong, each looked for in the repository
# and, where there is a build in Builds/web, in the build.
#
#   tools/seccheck.sh
#
# Prints a line a check and exits non-zero if any of them found something. The two readings of the code that
# §12.28 made by hand -- what the page's switches can be made to do, and what the game keeps in the browser --
# are listed at the end to be read, not asserted.
set -u
here="${0:A:h}"; proj="${here:h}"
cd "$proj" || exit 1
bad=0
say() { printf "  %-46s %s\n" "$1" "$2" }
fail() { say "$1" "FOUND: $2"; bad=1 }
ok()   { say "$1" "clear" }

echo "the repository"

# Keys, tokens and passwords, by shape, over every tracked text file and over the whole history.
shapes=(
  'AKIA[0-9A-Z]{16}'
  'gh[pousr]_[A-Za-z0-9]{36}'
  'xox[baprs]-[0-9A-Za-z-]{10,}'
  'AIza[0-9A-Za-z_-]{35}'
  'sk-[A-Za-z0-9_-]{20,}'
  '-----BEGIN [A-Z ]*PRIVATE KEY-----'
  '(VERCEL|GITHUB|AWS|OPENAI|ANTHROPIC)_(TOKEN|SECRET|KEY|PASSWORD)[[:space:]]*[:=][[:space:]]*[^$[:space:]]'
)
hits=""
for s in "${shapes[@]}"; do
  h=$(git grep -I -nE "$s" -- . 2>/dev/null | grep -v '^tools/seccheck.sh:' || true)
  [[ -n "$h" ]] && hits="$hits$h"$'\n'
done
[[ -z "$hits" ]] && ok "keys, tokens or passwords, by shape" || fail "keys, tokens or passwords, by shape" $'\n'"$hits"

# And in the history, which a later commit cannot clean.
hist=""
for s in 'AKIA[0-9A-Z]{16}' 'gh[pousr]_[A-Za-z0-9]{36}' 'sk-[A-Za-z0-9_-]{20,}'; do
  h=$(git log --all --oneline -G"$s" 2>/dev/null | head -5 || true)
  [[ -n "$h" ]] && hist="$hist$h"$'\n'
done
[[ -z "$hist" ]] && ok "the same, anywhere in the history" || fail "the same, anywhere in the history" $'\n'"$hist"

# Key and environment files.
keyf=$(git ls-files | grep -E '(^|/)\.env|\.pem$|\.key$|\.npmrc$|(^|/)auth\.json$|(^|/)\.vercel/' || true)
[[ -z "$keyf" ]] && ok "key or environment files tracked" || fail "key or environment files tracked" $'\n'"$keyf"

# Licensed files: the repository is public and they may not be in it (only their .meta).
lic=$(git ls-files | grep -E 'Assets/_Licensed/|StreamingAssets/Audio/licensed/|SourceArt/' | grep -v '\.meta$' || true)
[[ -z "$lic" ]] && ok "licensed files tracked" || fail "licensed files tracked" $'\n'"$lic"

# A home folder or a personal address in a tracked text file.
home=$(git grep -I -nE '/Users/[a-z]+|@gmail\.com' -- . 2>/dev/null | grep -v '^tools/seccheck.sh:' || true)
[[ -z "$home" ]] && ok "a home folder or an address, tracked" || fail "a home folder or an address, tracked" $'\n'"$home"

# A release build, not a development one.
ps=ProjectSettings/ProjectSettings.asset
devbuild=$(grep -cE '^  development:? 1|^  webGLEnableExceptions' "$ps" 2>/dev/null || true)
strip=$(grep -E '^  webGLExceptionSupport:' "$ps" | head -1 | tr -d ' ')
say "the build's own switches" "$strip (1 = explicitly thrown only)"
[[ "$strip" == "webGLExceptionSupport:1" ]] || { fail "exceptions are not 'explicitly thrown only'" "$strip"; }

echo
echo "the build in Builds/web"
if [[ -f Builds/web/index.html ]]; then
  # Only the build goes up, and nothing else: deploy.sh stages and checks it.
  out=$(tools/deploy.sh 2>&1 || true)
  echo "$out" | grep -qE '^deploy.sh: staged' && ok "staged against the list of what a build is made of" \
    || fail "deploy.sh refused the staged folder" $'\n'"$out"
  echo "$out" | grep -E '^deploy.sh: staged' | sed 's/^/  /'

  # Who the game talks to: every host in the unpacked build files.
  if [[ -x tools/.venv/bin/python ]]; then
    tmp=$(mktemp -d)
    tools/.venv/bin/python - "$tmp" <<'PY'
import brotli, glob, os, sys
out = sys.argv[1]
for f in glob.glob("Builds/web/Build/*.br"):
    with open(f, "rb") as r, open(os.path.join(out, os.path.basename(f)[:-3]), "wb") as w:
        w.write(brotli.decompress(r.read()))
PY
    cp Builds/web/Build/*.loader.js "$tmp/" 2>/dev/null || true
    hosts=$(strings "$tmp"/* 2>/dev/null | grep -oE 'https?://[A-Za-z0-9._-]+' | sort -u | grep -vE '^https?://(www\.)?(w3\.org|creativecommons\.org|khronos\.org|unity3d\.com|unity\.com|docs\.unity3d\.com|opensource\.org|schema\.org|incompetech\.com|sketchfab\.com|mocap\.cs\.cmu\.edu|polyhaven\.com|ambientcg\.com|scripts\.sil\.org|github\.com|developer\.mozilla\.org|emscripten\.org|localhost|ascendercorp\.com|bugs\.webkit\.org|bugzilla\.mozilla\.org|unicode\.org)' | grep -E '\.[a-z]{2,}$' || true)
    rm -rf "$tmp"
    [[ -z "$hosts" ]] && ok "hosts the build names, beyond its own text" || say "hosts the build names" $'\n'"$hosts"
  else
    say "hosts the build names" "skipped (no tools/.venv)"
  fi
else
  say "Builds/web" "no build staged; run Build.WebGL, then this again"
fi

echo
echo "read, not asserted (§12.28)"
# Every switch the address is read for: the arguments to PerfProbe.Param and Number, and GameRoot's seed.
switches=$(grep -rohE '(Param|Number|Flag)\("[a-z]+"' Assets/_Project/Scripts/ 2>/dev/null | grep -oE '"[a-z]+"' | tr -d '"' | sort -u | tr '\n' ' ')
switches="$switches$(grep -rohE 'IndexOf\("[a-z]+="' Assets/_Project/Scripts/ 2>/dev/null | grep -oE '"[a-z]+=' | tr -d '"=' | sort -u | tr '\n' ' ')"
say "the page's switches" "$switches"
[[ -n "${switches// /}" ]] || fail "no switches were found at all" "the pattern has gone stale, not the code"
# Every key it writes in the browser: the named constants the PlayerPrefs calls pass.
keys=$(grep -rhoE 'const string Key = "[^"]+"' Assets/_Project/Scripts/ 2>/dev/null | grep -oE '"[^"]+"' | tr -d '"' | sort -u | tr '\n' ' ')
say "what it keeps in the browser" "$keys"
[[ -n "${keys// /}" ]] || fail "no stored keys were found at all" "the pattern has gone stale, not the code"
say "  (and nothing about the person)" "settings, campaign progress, marks, tutor lines shown"

echo
(( bad == 0 )) && echo "seccheck: clear" || echo "seccheck: SOMETHING WAS FOUND, above"
exit $bad
