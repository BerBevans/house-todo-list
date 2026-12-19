using System.CodeDom.Compiler;
using System.Reflection;

namespace HouseTodoList.ArchitectureTests;

/// <summary>
/// An ID in product code has its own type, such as HouseId, so one kind can't be passed where another is expected.
/// The rule covers every method, constructor, lambda and local function parameter, and every property, named "id"
/// or with a name ending in "Id".
/// Known limits: fields and local variables, collections of IDs (<c>Guid[] jobIds</c>) and other spellings
/// (<c>jobID</c>) aren't checked.
/// </summary>
public class TypedIdRules
{
    private const BindingFlags DeclaredMembers =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly Type[] Primitives = [typeof(int), typeof(long), typeof(Guid), typeof(string)];

    private static readonly Assembly[] ProductAssemblies =
    [
        Assembly.Load("HouseTodoList.Core"),
        Assembly.Load("HouseTodoList.Adapters"),
        Assembly.Load("HouseTodoList.Web"),
    ];

    [Fact]
    public void EveryIdInProductCodeHasItsOwnType()
    {
        var offenders = ProductAssemblies.SelectMany(assembly => assembly.GetTypes()).SelectMany(PrimitiveIds).ToList();

        Assert.True(
            offenders.Count == 0,
            $"An ID must not be an int, long, Guid or string. Use its own type, such as HouseId in HouseTodoList.Core, or create one like it. Offending members: {string.Join("; ", offenders)}");
    }

    [Theory]
    [InlineData(typeof(TypedIdSamples.MethodParameter), "Guid houseId")]
    [InlineData(typeof(TypedIdSamples.ParameterNamedId), "Guid id")]
    [InlineData(typeof(TypedIdSamples.IntParameter), "Int32 houseId")]
    [InlineData(typeof(TypedIdSamples.LongParameter), "Int64 houseId")]
    [InlineData(typeof(TypedIdSamples.StringParameter), "String houseId")]
    [InlineData(typeof(TypedIdSamples.NullableParameter), "Guid houseId")]
    [InlineData(typeof(TypedIdSamples.ByReferenceParameter), "Guid houseId")]
    [InlineData(typeof(TypedIdSamples.PrivateMethodParameter), "Guid houseId")]
    [InlineData(typeof(TypedIdSamples.ConstructorParameter), "Guid houseId")]
    [InlineData(typeof(TypedIdSamples.RecordParameter), "Guid HouseId")]
    [InlineData(typeof(TypedIdSamples.IInterfaceParameter), "Guid houseId")]
    [InlineData(typeof(TypedIdSamples.LambdaParameter), "Guid houseId")]
    [InlineData(typeof(TypedIdSamples.LocalFunctionParameter), "Guid houseId")]
    [InlineData(typeof(TypedIdSamples.Property), "Guid HouseId")]
    [InlineData(typeof(TypedIdSamples.PropertyNamedId), "Guid Id")]
    [InlineData(typeof(TypedIdSamples.NullableProperty), "Guid HouseId")]
    public void APrimitiveIdIsReported(Type sample, string expected)
    {
        ArgumentNullException.ThrowIfNull(sample);

        var offenders = WithNestedTypes(sample).SelectMany(PrimitiveIds).ToList();

        Assert.NotEmpty(offenders);
        Assert.All(offenders, offender => Assert.EndsWith($"({expected})", offender, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(typeof(TypedIdSamples.TypedIds))]
    [InlineData(typeof(TypedIdSamples.OtherNames))]
    [InlineData(typeof(TypedIdSamples.GeneratedType))]
    [InlineData(typeof(TypedIdSamples.GeneratedMember))]
    public void OtherMembersAreNotReported(Type sample)
    {
        ArgumentNullException.ThrowIfNull(sample);

        Assert.Empty(WithNestedTypes(sample).SelectMany(PrimitiveIds));
    }

    /// <summary>
    /// The type's own members that hold an ID as a primitive, each as "Type.Member (Primitive name)". Lambdas and
    /// local functions are methods the compiler writes, on the type or on a type nested in it, so compiler-generated
    /// members are checked too. Only code a tool generated, marked [GeneratedCode], is left out.
    /// </summary>
    private static IEnumerable<string> PrimitiveIds(Type type)
    {
        if (IsToolGenerated(type))
        {
            return [];
        }

        var parameters = type.GetMethods(DeclaredMembers)
            .Concat<MethodBase>(type.GetConstructors(DeclaredMembers))
            .Where(method => !IsToolGenerated(method))
            .SelectMany(method => method.GetParameters()
                .Select(parameter => (Member: method.Name, parameter.Name, Type: parameter.ParameterType)));
        var properties = type.GetProperties(DeclaredMembers)
            .Where(property => !IsToolGenerated(property))
            .Select(property => (Member: property.Name, Name: (string?)property.Name, Type: property.PropertyType));

        return parameters.Concat(properties)
            .Where(value => IsIdName(value.Name) && Primitives.Contains(Unwrap(value.Type)))
            .Select(value => $"{type.FullName}.{value.Member} ({Unwrap(value.Type).Name} {value.Name})");
    }

    private static bool IsIdName(string? name) =>
        name is not null && (name == "id" || name.EndsWith("Id", StringComparison.Ordinal));

    /// <summary>The type itself, without any <c>ref</c>, <c>in</c> or <c>out</c>, and without <c>Nullable</c>.</summary>
    private static Type Unwrap(Type type)
    {
        var value = type.IsByRef ? type.GetElementType()! : type;

        return Nullable.GetUnderlyingType(value) ?? value;
    }

    private static bool IsToolGenerated(MemberInfo? member) =>
        member is not null && (member.IsDefined(typeof(GeneratedCodeAttribute), inherit: false) || IsToolGenerated(member.DeclaringType));

    private static IEnumerable<Type> WithNestedTypes(Type type) =>
        type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic).SelectMany(WithNestedTypes).Prepend(type);
}
