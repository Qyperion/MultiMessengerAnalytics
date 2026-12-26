#!/usr/bin/env bash
# Sourced by test.sh and e2e.sh. Usage: resolve_class <tests folder> <FQN or bare class name> -> prints the FQN.
resolve_class() {
    local tests="$1" name="$2" file ns
    case "$name" in
        *.*) printf '%s' "$name"; return ;;
    esac
    file=$(grep -rl --include='*.cs' -E "class ${name}\b" "$tests" | head -1)
    if [ -n "$file" ]; then
        ns=$(grep -m1 -E '^namespace ' "$file" | sed -E 's/^namespace +([A-Za-z0-9_.]+).*/\1/')
        if [ -n "$ns" ]; then
            printf '%s.%s' "$ns" "$name"
            return
        fi
    fi
    echo "WARN: no class '${name}' found under ${tests}; passing the name through as-is" >&2
    printf '%s' "$name"
}
