# Benchmarks

BenchmarkDotNet numbers for rendering, hit-testing, dragging, undo history and serialization, all over the same seeded scene of mixed shapes (see `Scene.cs`).

    dotnet run -c Release --project benchmarks/Ambit.Benchmarks -- --filter *

Pick one group with e.g. `--filter *Controller*`, or add `--job short` for a quicker, rougher pass. In Git Bash, quote the filter (`'*'`).
