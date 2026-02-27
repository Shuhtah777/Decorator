# Задача 3: Decorator — додаємо поведінку без змін класу

## Що було не так

```csharp
// ❌ Єдиний варіант "без патерну" — змінити стабільний клас
public class UppercaseRule : IRule {
    public List<Finding> Check(string input) {
        var sw = Stopwatch.StartNew();     // ← зміна #1
        // ... оригінальна логіка ...
        sw.Stop();
        Log(sw.ElapsedMilliseconds);       // ← зміна #2
    }
}
```

**Проблеми:**
- Порушено **OCP** — клас, який "закрито для змін", довелося змінити
- Правило тепер відповідає за **дві** речі — порушення **SRP**
- Щоб додати метрики до `MinLengthRule`, `NoDigitsRule` і т.д. — копіюємо той самий код ×N

---

## Патерн: Decorator

> Прикріплює нові обов'язки до об'єкта **динамічно**, обгортаючи його в інший об'єкт того самого типу.

### Ключова ідея

```
       IRule
         ▲
    ┌────┴─────────────────────────────────┐
    │                                      │
UppercaseRule              RuleWithMetricsDecorator
(оригінал, незмінний)          │
                               ├── _inner: IRule  ← тримає посилання на оригінал
                               └── Check() → вимірює → _inner.Check() → записує метрику
```

Декоратор **реалізує той самий інтерфейс** → для `Analyzer` це прозоро. Він не знає, чи правило "голе" чи обгорнуте.

---

## Структура рішення

```
IRule
  ├── UppercaseRule            — бізнес-логіка (не змінено)
  ├── RuleWithMetricsDecorator — замір часу + статистика
  └── RuleWithLoggingDecorator — логування входу/виходу

IMetricsSink
  ├── ConsoleMetricsSink       — вивід у консоль
  └── InMemoryMetricsSink      — для тестів (перевіряємо записані метрики)
```

---

## Стекування декораторів

Декоратори можна вкладати один в одного в довільному порядку:

```csharp
IRule rule =
    new RuleWithLoggingDecorator(       // шар 3 — зовнішній
        new RuleWithMetricsDecorator(   // шар 2
            new UppercaseRule()));      // шар 1 — ядро
```

При виклику `rule.Check("hello")`:
```
LoggingDecorator.Check("hello")
  → [LOG] → UppercaseRule.Check("hello")
  → MetricsDecorator.Check("hello")
    → Stopwatch.Start()
    → UppercaseRule.Check("hello")   ← оригінальна логіка
    → Stopwatch.Stop()
    → sink.Record(...)
  → [LOG] ← UppercaseRule повернув 1 findings
```

---

## Як додати новий декоратор

```csharp
// Новий декоратор: кешування результатів
public class RuleWithCachingDecorator : IRule
{
    private readonly IRule _inner;
    private readonly Dictionary<string, List<Finding>> _cache = new();

    public string Name => _inner.Name;

    public RuleWithCachingDecorator(IRule inner) => _inner = inner;

    public List<Finding> Check(string input)
    {
        if (_cache.TryGetValue(input, out var cached))
            return cached;

        var result = _inner.Check(input);
        _cache[input] = result;
        return result;
    }
}
```

`UppercaseRule`, `Analyzer`, `RuleFactory` — **не чіпаємо**. ✅

---

## Як тепер виглядає тест

```csharp
// Тестуємо декоратор ізольовано через InMemoryMetricsSink
var sink = new InMemoryMetricsSink();
var rule = new RuleWithMetricsDecorator(new UppercaseRule(), sink);

rule.Check("VALID");   // OK — 0 findings
rule.Check("invalid"); // FAIL — 1 finding

// Перевіряємо метрики
Assert.Equal(2, sink.Records.Count);
Assert.Equal(0, sink.Records[0].FindingCount);
Assert.Equal(1, sink.Records[1].FindingCount);
Assert.Equal(2, rule.InvocationCount);

// UppercaseRule взагалі не потрібен у цьому тесті — можна мокати
```

---

## Порівняння підходів

| | Зміна класу | Декоратор |
|---|---|---|
| `UppercaseRule` змінено | ✅ Так | ❌ Ні |
| Перевикористання метрик | ❌ Копіювати | ✅ `new RuleWithMetrics(anyRule)` |
| Тестування метрик окремо | ❌ Неможливо | ✅ `InMemoryMetricsSink` |
| Стекування поведінок | ❌ | ✅ Logging + Metrics + Caching |
| Порушення OCP | ✅ Так | ❌ Ні |

---

## Принципи що задовольняємо

| Принцип | Як |
|---|---|
| **OCP** | `UppercaseRule` закрито для змін — нова поведінка через обгортку |
| **SRP** | Правило = валідація. Декоратор = метрики. Кожен клас — одна відповідальність |
| **DIP** | Декоратор залежить від `IRule`, а не від `UppercaseRule` — можна обгорнути будь-яке правило |
| **Composition over Inheritance** | Поведінка розширюється через вкладення об'єктів, а не через наслідування |
