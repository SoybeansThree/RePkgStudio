using System.Reflection;

// 轻量测试运行器：直接反射调用 xUnit 测试，不依赖 vstest testhost。
// 在受限终端里 vstest 可能因无法监控父进程而启动失败，此时可用本工具运行同一批测试。
var assembly = Assembly.Load("RePkgStudio.Core.Tests");
var passed = 0;
var failed = 0;
var skipped = 0;

foreach (var type in assembly.GetTypes().Where(t => t.IsClass && !t.IsAbstract && t.IsPublic).OrderBy(t => t.FullName))
{
    var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
        .Where(m => m.GetCustomAttributes(true).Any(a => a.GetType().Name is "FactAttribute" or "TheoryAttribute"))
        .OrderBy(m => m.Name);

    foreach (var method in methods)
    {
        var attributes = method.GetCustomAttributes(true);
        var fact = attributes.First(a => a.GetType().Name is "FactAttribute" or "TheoryAttribute");
        var skip = fact.GetType().GetProperty("Skip")?.GetValue(fact) as string;
        if (!string.IsNullOrEmpty(skip))
        {
            skipped++;
            Console.WriteLine($"SKIP  {type.Name}.{method.Name}: {skip}");
            continue;
        }

        var cases = new List<object?[]>();
        var theoryData = attributes.Where(a => a.GetType().Name == "InlineDataAttribute").ToList();
        if (theoryData.Count > 0)
        {
            foreach (var data in theoryData)
            {
                var values = data.GetType().GetMethod("GetData")!.Invoke(data, [method]) as IEnumerable<object?[]>;
                if (values is not null)
                {
                    cases.AddRange(values);
                }
            }
        }
        else
        {
            cases.Add([]);
        }

        foreach (var testArgs in cases)
        {
            var display = cases.Count > 1 || testArgs.Length > 0
                ? $"{type.Name}.{method.Name}({string.Join(", ", testArgs.Select(a => a?.ToString() ?? "null"))})"
                : $"{type.Name}.{method.Name}";
            try
            {
                var instance = method.IsStatic ? null : Activator.CreateInstance(type);
                var result = method.Invoke(instance, testArgs);
                if (result is Task task)
                {
                    await task;
                }
                else if (result is ValueTask valueTask)
                {
                    await valueTask;
                }

                passed++;
                Console.WriteLine($"PASS  {display}");
            }
            catch (Exception ex)
            {
                var error = ex is TargetInvocationException { InnerException: not null } tie ? tie.InnerException! : ex;
                failed++;
                Console.WriteLine($"FAIL  {display}{Environment.NewLine}      {error.GetType().Name}: {error.Message}");
            }
        }
    }
}

Console.WriteLine();
Console.WriteLine($"总计：{passed + failed + skipped}，通过 {passed}，失败 {failed}，跳过 {skipped}");
return failed == 0 ? 0 : 1;
