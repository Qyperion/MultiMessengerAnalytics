# Formats the solution when a .cs file has uncommitted changes, so the encoding and the line endings that
# .editorconfig asks for hold even after an edit made outside the IDE. Run it before a commit.
$repo = Split-Path -Parent $PSScriptRoot
$dirtyCs = git -C $repo status --porcelain -- '*.cs'
if ($dirtyCs) {
    dotnet format "$repo\MultiMessengerAnalytics.slnx" --verbosity quiet
}
