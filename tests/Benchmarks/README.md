# MultiMessengerAnalytics Benchmarks

This project contains benchmarks for measuring the performance of dialog statistics calculations.

## Two kinds of measurement

- **Statistics benchmarks** (`DialogStatisticsBenchmark`) measure the daily chat of the large generated world
  (`WorldGenerator` in `tests/TestData`, the same messages on every machine) unless a dialog of your own is configured —
  see the configuration section below. The generated chat is mapped as the app maps a live messenger's messages, so its
  reactions, text entities, replies and edits are part of the measured work; of an exported dialog `BenchmarkDataLoader`
  carries over only text, dates, media type, the forwarded flag and completed calls, so those, and what a service
  message records (a join, a leave, a rename), are not. `Full DialogStatistics` runs the whole analysis; every other
  benchmark builds one module the way the analysis does — over the shared context and whole-dialog cache, built once
  in the setup — so its number is that module's own work.
- **Assembly-path benchmarks** (`MessageAssemblyBenchmark`) and the **memory report**
  build their own synthetic corpus (`SyntheticDialogFactory`), and `LiteDbCacheBenchmark` writes a synthetic payload
  to a temp-file database; none needs a data file, so they run anywhere:

```powershell
# Merge shape: allocation and time against the bare projection floor
dotnet run -c Release --project tests/Benchmarks/Benchmarks.csproj -- --filter "*MessageAssembly*" --job short

# Retained footprint: chunks vs assembled corpus, transient allocation, GC/LOH churn
dotnet run -c Release --project tests/Benchmarks/Benchmarks.csproj -- --memory-report

# Cache: a new LiteDatabase per operation vs one shared instance
dotnet run -c Release --project tests/Benchmarks/Benchmarks.csproj -- --filter "*LiteDbCache*" --job short
```

## Prerequisites

None: without a configured file the statistics benchmarks measure the generated chat. To measure a dialog of your own,
export it from the application UI:

1. Open the application
2. Navigate to a dialog's statistics page
3. Click the **"Export messages"** button
4. Save the JSON file

## Configuration

The data file is looked up in this order: user secrets, the environment variable, then `Data/messages.json`; with none
of them the generated chat is measured. A configured path to a missing file stops the run with an error.

### Option 1: User Secrets (Recommended)

User Secrets keep your file path out of source control; the project already carries its `UserSecretsId`:

```powershell
# Navigate to benchmarks project
cd tests/Benchmarks

# Set your data path
dotnet user-secrets set "Benchmark:DataPath" "C:\path\to\your\dialog_export.json"

# Verify it's set
dotnet user-secrets list
```

### Option 2: Environment Variable

```powershell
# PowerShell
$env:BENCHMARK_DATA_PATH = "C:\path\to\your\dialog_export.json"
```

```bash
# Bash
export BENCHMARK_DATA_PATH="/path/to/your/dialog_export.json"
```

### Option 3: Data folder

Save the export as `tests/Benchmarks/Data/messages.json`. The folder ignores JSON files, and the build copies the file
beside the executable.

## Running Benchmarks

### From Visual Studio

1. Right-click on the **Benchmarks** project
2. Select **"Set as Startup Project"**
3. Change configuration to **Release** (important for accurate results!)
4. Select a launch profile from the dropdown:
   - **Benchmark (Quiet)** - Full benchmark run, iteration details filtered out
   - **Benchmark (Verbose)** - Full benchmark run with BenchmarkDotNet's complete log
   - **Benchmark (Dry Run)** - Quick test to verify setup
   - **Benchmark (Short Run)** - Faster run with less iterations
   - **Memory Report** - Retained footprint of the synthetic corpus, no data file needed
5. Press **F5** or click **Start**

### From Command Line

```powershell
# Full benchmark run
dotnet run -c Release --project tests/Benchmarks/Benchmarks.csproj -- --filter "*"

# Quick dry run (for testing setup)
dotnet run -c Release --project tests/Benchmarks/Benchmarks.csproj -- --filter "*" --job dry

# Short run (faster, less accurate)
dotnet run -c Release --project tests/Benchmarks/Benchmarks.csproj -- --filter "*" --job short

# Run with filter
dotnet run -c Release --project tests/Benchmarks/Benchmarks.csproj -- --filter "*DialogStatistics*"
```

## Expected Output

```text
| Method                | Mean     | Error   | StdDev  | Allocated |
|---------------------- |---------:|--------:|--------:|----------:|
| Full DialogStatistics | XX.XX ms | X.XX ms | X.XX ms |   XX MB   |
```

## Security Note

⚠️ **Do not commit your exported dialog files to the repository!**

The `.gitignore` is configured to exclude JSON files from the `Data/` folder.
User Secrets are stored outside the repository in your user profile.

