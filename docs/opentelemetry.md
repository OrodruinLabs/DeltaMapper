# OpenTelemetry Tracing

## Overview

`DeltaMapper.OpenTelemetry` emits a `System.Diagnostics.Activity` span for each map run through the mapping pipeline, nested maps included, from an `ActivitySource` named `"DeltaMapper"`. The OpenTelemetry .NET SDK, or any `ActivityListener`, can collect them.

## Install

```bash
dotnet add package DeltaMapper.OpenTelemetry
```

## Usage

```csharp
var config = MapperConfiguration.Create(cfg =>
{
    cfg.AddProfile<UserProfile>();
    cfg.AddMapperTracing();
});
```

With several [`AddDeltaMapper` calls](api-reference.md#several-calls-160), each module can call `AddMapperTracing()`: the middleware is added once, so a map call produces one span.

Wire up the `"DeltaMapper"` source in your OpenTelemetry SDK setup:

```csharp
builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing
        .AddSource("DeltaMapper")
        .AddOtlpExporter());
```

## Span Details

Each span is named `"Map {SourceType} -> {DestType}"` and carries:

| Tag | Value |
|---|---|
| `mapper.source_type` | Fully-qualified source type name |
| `mapper.dest_type` | Fully-qualified destination type name |

On error: span status is set to `Error`, with the exception's full type name as its description, and an `"exception"` event carries `exception.type`. `exception.message` is exported only when the exception is a `DeltaMapperException`: the message of any other exception can contain the value being mapped.

## Performance notes

When nothing listens to the `"DeltaMapper"` source, the middleware checks `ActivitySource.HasListeners()` and creates no span.

Registering the middleware still has a cost even then. Every `Map` call runs through the middleware pipeline, which allocates a small closure per call, and the direct path to `[GenerateMap]` source-generated maps is turned off while any middleware is registered. Measure on your own hot paths before enabling tracing there.
