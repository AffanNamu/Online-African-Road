#!/usr/bin/env bash
# Prints compile errors of the Unity scripts that are NOT stub gaps (see README.md). Exit 1 if any.
cd "$(dirname "$0")"
out=$(dotnet build -nologo -v q 2>&1 | grep -E " error " | sed 's/\[.*//' | sed 's#.*/Assets/_Project/##' | sort -u)
# Only an error about something missing (a member, a type, a constructor) can come from a gap in the stubs; every other error, a double definition for instance, is ours wherever it stands. The compiler
# stops at such an error before it looks at the rest, so hiding one hides everything behind it.
gap='error (CS1061|CS0117|CS0234|CS0246|CS0103|CS1729|CS0115|CS0535|CS0012):'
ours=$(echo "$out" | grep -vE "$gap"); out=$(echo "$out" | grep -E "$gap")
while IFS= read -r pat; do [ -n "$pat" ] && out=$(echo "$out" | grep -vF "$pat"); done < known-noise.txt
out=$(printf '%s\n%s' "$ours" "$out")
if [ -n "$(echo "$out" | tr -d '[:space:]')" ]; then echo "$out"; exit 1; fi
echo "semcheck: no errors outside the known stub gaps"
