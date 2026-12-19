using System.CodeDom.Compiler;
using HouseTodoList.Core;

namespace HouseTodoList.ArchitectureTests;

/// <summary>Examples for <see cref="TypedIdRules"/>, most of them deliberately bad. Nothing runs them.</summary>
internal static class TypedIdSamples
{
    internal static class MethodParameter
    {
        public static string Show(Guid houseId) => houseId.ToString();
    }

    internal static class ParameterNamedId
    {
        public static string Show(Guid id) => id.ToString();
    }

    internal static class IntParameter
    {
        public static int Next(int houseId) => houseId + 1;
    }

    internal static class LongParameter
    {
        public static long Next(long houseId) => houseId + 1;
    }

    internal static class StringParameter
    {
        public static int Length(string houseId) => houseId.Length;
    }

    internal static class NullableParameter
    {
        public static bool IsMissing(Guid? houseId) => houseId is null;
    }

    internal static class ByReferenceParameter
    {
        public static void Make(out Guid houseId) => houseId = Guid.NewGuid();
    }

    internal static class PrivateMethodParameter
    {
        public static string ShowNew() => Show(Guid.NewGuid());

        private static string Show(Guid houseId) => houseId.ToString();
    }

    internal abstract class ConstructorParameter(Guid houseId)
    {
        public string Shown { get; } = houseId.ToString();
    }

    internal abstract record RecordParameter(Guid HouseId);

    internal interface IInterfaceParameter
    {
        void Remove(Guid houseId);
    }

    internal static class LambdaParameter
    {
        public static Func<Guid, string> Shower() => houseId => houseId.ToString();
    }

    internal static class LocalFunctionParameter
    {
        public static string ShowNew()
        {
            return Show(Guid.NewGuid());

            static string Show(Guid houseId) => houseId.ToString();
        }
    }

    internal abstract class Property
    {
        public Guid HouseId { get; set; }
    }

    internal abstract class PropertyNamedId
    {
        public Guid Id { get; set; }
    }

    internal abstract class NullableProperty
    {
        public Guid? HouseId { get; set; }
    }

    internal abstract class TypedIds(HouseId houseId, MemberId? memberId)
    {
        public HouseId HouseId { get; } = houseId;

        public MemberId? Id { get; } = memberId;
    }

    internal abstract class OtherNames(Guid value, string paid)
    {
        public Guid Value { get; } = value;

        public string Paid { get; } = paid;
    }

    [GeneratedCode("sample", "1.0")]
    internal static class GeneratedType
    {
        public static string Show(Guid houseId) => houseId.ToString();
    }

    internal abstract class GeneratedMember
    {
        [GeneratedCode("sample", "1.0")]
        public Guid HouseId { get; set; }
    }
}
