using NUnit.Framework;

// The suite's fixtures run side by side, one to a core, and a fixture's own tests one after
// another: the sim keeps no state of its own between calls, and TestData's caches are locked.
// A fixture that cannot share the machine says so with [NonParallelizable].
[assembly: Parallelizable(ParallelScope.Fixtures)]
