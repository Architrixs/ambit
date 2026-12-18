using BenchmarkDotNet.Running;

BenchmarkSwitcher.FromAssembly(typeof(Ambit.Benchmarks.Scene).Assembly).Run(args);
