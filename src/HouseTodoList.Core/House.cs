namespace HouseTodoList.Core;

/// <summary>The house whose jobs the app keeps. There is exactly one for now (ADR 0005).</summary>
public sealed record House(HouseId Id, string Name);
