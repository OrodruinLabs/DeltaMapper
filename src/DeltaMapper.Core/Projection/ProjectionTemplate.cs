using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Runtime;
using System.Linq.Expressions;
using DeltaMapper.Configuration.Strict;

namespace DeltaMapper.Projection;

/// <summary>A built projection with its parameters as placeholders; shared by every call, never changed.</summary>
/// <remarks>A map without parameters hands out the built expression itself, with no copy.</remarks>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal sealed class ProjectionTemplate
{
    private readonly LambdaExpression _lambda;
    private readonly ProjectionParameterSlot[] _slots;

    private ProjectionTemplate(LambdaExpression lambda, ProjectionParameterSlot[] slots)
    {
        _lambda = lambda;
        _slots = slots;
    }

    /// <summary>Replaces each parameter marker in <paramref name="built"/> with its slot's placeholder.</summary>
    internal static ProjectionTemplate From(LambdaExpression built)
    {
        var rewriter = new MarkerRewriter();
        var lambda = (LambdaExpression)rewriter.Visit(built);
        return new ProjectionTemplate(lambda, [.. rewriter.Slots]);
    }

    /// <summary>The parameters the projection needs, by name, with their types.</summary>
    internal IReadOnlyDictionary<string, Type> Parameters => _slots.ToDictionary(slot => slot.Name, slot => slot.Type, StringComparer.Ordinal);

    /// <summary>The expression for one call: the template with a fresh holder per parameter.</summary>
    /// <remarks>Throws <see cref="DeltaMapperException"/> naming a parameter that is missing or mistyped.</remarks>
    internal LambdaExpression Bind(IReadOnlyDictionary<string, object?> values)
    {
        if (_slots.Length == 0)
            return _lambda;

        var fresh = new Dictionary<ConstantExpression, ConstantExpression>(_slots.Length);
        foreach (var slot in _slots)
        {
            if (!values.TryGetValue(slot.Name, out var value))
                throw new DeltaMapperException($"{Pair} needs the parameter '{slot.Name}' ({TypeDisplay.Name(slot.Type)}); supply it.");
            if (!slot.TryBind(value, out var holder))
                throw new DeltaMapperException(
                    $"{Pair}: the parameter '{slot.Name}' is a {TypeDisplay.Name(slot.Type)}, " +
                    $"but the value is {(value is null ? "null" : "a " + TypeDisplay.Name(value.GetType()))}.");
            fresh[slot.Placeholder] = holder;
        }

        return (LambdaExpression)new PlaceholderSwap(fresh).Visit(_lambda);
    }

    private string Pair => $"Projection {_lambda.Parameters[0].Type.Name} → {_lambda.ReturnType.Name}";

    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    private sealed class MarkerRewriter : ExpressionVisitor
    {
        private readonly Dictionary<string, ProjectionParameterSlot> _slots = new(StringComparer.Ordinal);

        public IEnumerable<ProjectionParameterSlot> Slots => _slots.Values;

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (!ProjectionParameterMarker.IsMarker(node))
                return base.VisitMethodCall(node);

            var (name, type) = ProjectionParameterMarker.Read(node);
            if (!_slots.TryGetValue(name, out var slot))
                _slots[name] = slot = ProjectionParameterSlot.Create(name, type);
            else if (slot.Type != type)
                throw new DeltaMapperException(
                    $"The projection parameter '{name}' is used as {TypeDisplay.Name(slot.Type)} and as {TypeDisplay.Name(type)}.");

            return slot.Read();
        }
    }

    private sealed class PlaceholderSwap(Dictionary<ConstantExpression, ConstantExpression> fresh) : ExpressionVisitor
    {
        protected override Expression VisitConstant(ConstantExpression node)
            => fresh.TryGetValue(node, out var replacement) ? replacement : node;
    }
}
