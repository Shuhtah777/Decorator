using System.Diagnostics;


public record Finding(string Code, string Message);

public interface IRule
{
    string Name { get; }
    List<Finding> Check(string input);
}


public class UppercaseRule : IRule
{
    public string Name => "UppercaseRule";

    public List<Finding> Check(string input)
    {
        return input == input.ToUpperInvariant()
            ? new List<Finding>()
            : new List<Finding> { new Finding("UppercaseRule", "Input is not uppercase") };
    }
}


public class RuleWithMetricsDecorator : IRule
{
    private readonly IRule _inner;          
    private readonly IMetricsSink _sink;   


    public int InvocationCount { get; private set; }
    public long TotalElapsedMs { get; private set; }
    public long LastElapsedMs { get; private set; }

    public string Name => _inner.Name;

    public RuleWithMetricsDecorator(IRule inner, IMetricsSink? sink = null)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _sink = sink ?? new ConsoleMetricsSink();
    }

    public List<Finding> Check(string input)
    {
        var sw = Stopwatch.StartNew();

        List<Finding> findings;
        try
        {
            findings = _inner.Check(input);
        }
        finally
        {
            sw.Stop();
            LastElapsedMs = sw.ElapsedMilliseconds;
            TotalElapsedMs += sw.ElapsedMilliseconds;
            InvocationCount++;
        }

        _sink.Record(new RuleMetric(
            RuleName: _inner.Name,
            Input: input,
            ElapsedMs: LastElapsedMs,
            FindingCount: findings.Count,
            Invocation: InvocationCount
        ));

        return findings;
    }
}

public record RuleMetric(
    string RuleName,
    string Input,
    long ElapsedMs,
    int FindingCount,
    int Invocation
);

public interface IMetricsSink
{
    void Record(RuleMetric metric);
}

public class ConsoleMetricsSink : IMetricsSink
{
    public void Record(RuleMetric m) =>
        Console.WriteLine(
            $"[METRICS] {m.RuleName} | #{m.Invocation} | {m.ElapsedMs}ms " +
            $"| findings:{m.FindingCount} | input:\"{m.Input}\"");
}

public class InMemoryMetricsSink : IMetricsSink
{
    private readonly List<RuleMetric> _records = new();
    public IReadOnlyList<RuleMetric> Records => _records;

    public void Record(RuleMetric metric) => _records.Add(metric);
}

public class RuleWithLoggingDecorator : IRule
{
    private readonly IRule _inner;

    public string Name => _inner.Name;

    public RuleWithLoggingDecorator(IRule inner)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    }

    public List<Finding> Check(string input)
    {
        Console.WriteLine($"[LOG] → {_inner.Name}.Check(\"{input}\")");
        var findings = _inner.Check(input);
        Console.WriteLine($"[LOG] ← {_inner.Name} повернув {findings.Count} findings");
        return findings;
    }
}

public class Analyzer
{
    private readonly IReadOnlyList<IRule> _rules;

    public Analyzer(IReadOnlyList<IRule> rules) => _rules = rules;

    public List<Finding> Run(string input)
    {
        var findings = new List<Finding>();
        foreach (var rule in _rules)
        {
            var result = rule.Check(input);
            findings.AddRange(result);
        }
        return findings;
    }
}


class Program
{
    static void Main()
    {
        var inputs = new[] { "HELLO", "hello", "Hello World", "VALID" };

        Console.WriteLine("=== Варіант А: UppercaseRule + MetricsDecorator ===\n");

        var sink = new InMemoryMetricsSink();
        var wrapped = new RuleWithMetricsDecorator(new UppercaseRule(), sink);
        var analyzer = new Analyzer(new[] { wrapped });

        foreach (var input in inputs)
        {
            var result = analyzer.Run(input);
            Console.WriteLine($"  \"{input}\" → {(result.Count == 0 ? "OK" : $"X {result[0].Message}")}");
        }

        Console.WriteLine($"\n  Всього викликів:   {wrapped.InvocationCount}");
        Console.WriteLine($"  Загальний час:     {wrapped.TotalElapsedMs}ms");
        Console.WriteLine($"  Середній час:      {(double)wrapped.TotalElapsedMs / wrapped.InvocationCount:F2}ms");

        Console.WriteLine("\n=== Варіант Б: Logging → Metrics → UppercaseRule ===\n");

        IRule stacked =
            new RuleWithLoggingDecorator(     
                new RuleWithMetricsDecorator(   
                    new UppercaseRule()));       

        var analyzer2 = new Analyzer(new[] { stacked });
        analyzer2.Run("hello");

        Console.WriteLine("\n=== Варіант В: перевірка метрик у тестах ===\n");

        var testSink = new InMemoryMetricsSink();
        var testRule = new RuleWithMetricsDecorator(new UppercaseRule(), testSink);

        testRule.Check("UPPER");  
        testRule.Check("lower");  

        Console.WriteLine($"  Записів у sink: {testSink.Records.Count}");
        Console.WriteLine($"  Перший запис:   findings={testSink.Records[0].FindingCount}  (очікуємо 0)");
        Console.WriteLine($"  Другий запис:   findings={testSink.Records[1].FindingCount}  (очікуємо 1)");
    }
}