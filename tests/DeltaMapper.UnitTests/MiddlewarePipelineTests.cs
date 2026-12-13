using DeltaMapper.Middleware;
using DeltaMapper.Runtime;
using DeltaMapper.UnitTests.TestModels;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

public class MiddlewarePipelineTests
{
    [Fact]
    public void Execute_NoMiddleware_CallsCoreDirectly()
    {
        var pipeline = new MappingPipeline(Array.Empty<IMappingMiddleware>());
        var coreCalled = false;
        var config = new MapperConfiguration();
        var ctx = new MapperContext(config);

        var result = pipeline.Execute("source", typeof(string), ctx, () =>
        {
            coreCalled = true;
            return "result";
        });

        coreCalled.Should().BeTrue();
        result.Should().Be("result");
    }

    [Fact]
    public void Execute_SingleMiddleware_WrapsCore()
    {
        var order = new List<string>();
        var middleware = new TestMiddleware("M1", order);
        var pipeline = new MappingPipeline(new[] { middleware });
        var config = new MapperConfiguration();
        var ctx = new MapperContext(config);

        var result = pipeline.Execute("source", typeof(string), ctx, () =>
        {
            order.Add("core");
            return "result";
        });

        order.Should().Equal("M1-before", "core", "M1-after");
        result.Should().Be("result");
    }

    [Fact]
    public void Execute_MultipleMiddleware_ExecuteInOrder()
    {
        var order = new List<string>();
        var middlewares = new IMappingMiddleware[]
        {
            new TestMiddleware("M1", order),
            new TestMiddleware("M2", order)
        };
        var pipeline = new MappingPipeline(middlewares);
        var config = new MapperConfiguration();
        var ctx = new MapperContext(config);

        var result = pipeline.Execute("source", typeof(string), ctx, () =>
        {
            order.Add("core");
            return "result";
        });

        order.Should().Equal("M1-before", "M2-before", "core", "M2-after", "M1-after");
    }

    [Fact]
    public void Map_ToExistingDestinationThroughMiddleware_RunsMiddlewareAndFillsThatInstance()
    {
        RecordingMiddleware.Calls.Clear();
        var mapper = MapperConfiguration
            .Create(cfg =>
            {
                cfg.AddProfile<UserProfile>();
                cfg.Use<RecordingMiddleware>();
            })
            .CreateMapper();
        var source = new User { Id = 10, FirstName = "Diana", LastName = "Prince" };
        var existing = new UserDto { Id = 99, FirstName = "Old", LastName = "Values" };

        var result = mapper.Map(source, existing);

        result.Should().BeSameAs(existing);
        existing.Id.Should().Be(10);
        existing.FirstName.Should().Be("Diana");
        RecordingMiddleware.Calls.Should().ContainSingle().Which.Should().Be((source, typeof(UserDto)));
    }

    [Fact]
    public void Map_ToNewDestinationThroughMiddleware_RunsMiddlewareAndMapsTheSource()
    {
        RecordingMiddleware.Calls.Clear();
        var mapper = MapperConfiguration
            .Create(cfg =>
            {
                cfg.AddProfile<UserProfile>();
                cfg.Use<RecordingMiddleware>();
            })
            .CreateMapper();
        var source = new User { Id = 10, FirstName = "Diana", LastName = "Prince" };

        var result = mapper.Map<UserDto>(source);

        result.Id.Should().Be(10);
        result.FirstName.Should().Be("Diana");
        RecordingMiddleware.Calls.Should().ContainSingle().Which.Should().Be((source, typeof(UserDto)));
    }

    private sealed class UserProfile : Profile
    {
        public UserProfile() => CreateMap<User, UserDto>();
    }

    private sealed class RecordingMiddleware : IMappingMiddleware
    {
        public static List<(object Source, Type DestType)> Calls { get; } = [];

        public object Map(object source, Type destType, MapperContext ctx, Func<object> next)
        {
            Calls.Add((source, destType));
            return next();
        }
    }

    private class TestMiddleware : IMappingMiddleware
    {
        private readonly string _name;
        private readonly List<string> _order;

        public TestMiddleware(string name, List<string> order)
        {
            _name = name;
            _order = order;
        }

        public object Map(object source, Type destType, MapperContext ctx, Func<object> next)
        {
            _order.Add($"{_name}-before");
            var result = next();
            _order.Add($"{_name}-after");
            return result;
        }
    }
}
