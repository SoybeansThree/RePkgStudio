using Xunit;

// SettingsStoreTests 会临时改写进程级环境变量，因此测试串行执行。
[assembly: CollectionBehavior(DisableTestParallelization = true)]
