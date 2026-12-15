using System.Diagnostics;
using DeltaMapper;
using DeltaMapper.AotSmoke;
using DeltaMapper.OpenTelemetry;
using Microsoft.Extensions.DependencyInjection;

var spans = 0;
using var listener = new ActivityListener
{
    ShouldListenTo = source => source.Name == "DeltaMapper",
    Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
    ActivityStopped = _ => Interlocked.Increment(ref spans),
};
ActivitySource.AddActivityListener(listener);

var services = new ServiceCollection();
services.AddDeltaMapper(builder => builder.UseGeneratedMaps());
using var provider = services.BuildServiceProvider();

var mappers = new (string EntryPoint, IMapper Mapper)[]
{
    ("AddDeltaMapper", provider.GetRequiredService<IMapper>()),
    ("MapperConfiguration.Create", MapperConfiguration.Create(builder => builder.UseGeneratedMaps()).CreateMapper()),
    ("With middleware", MapperConfiguration.Create(builder => builder.UseGeneratedMaps().Use<CountingMiddleware>().AddMapperTracing()).CreateMapper()),
};

var failures = mappers.SelectMany(entry => new SmokeChecks(entry.Mapper, entry.EntryPoint).Run()).ToList();

if (CountingMiddleware.Runs == 0)
    failures.Add("With middleware: the counting middleware never ran");

if (Volatile.Read(ref spans) == 0)
    failures.Add("With middleware: the tracing middleware emitted no span");

foreach (var failure in failures)
    Console.Error.WriteLine(failure);

Console.WriteLine(failures.Count == 0 ? "AOT smoke: every check passed" : $"AOT smoke: {failures.Count} checks failed");
return failures.Count == 0 ? 0 : 1;
