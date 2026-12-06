namespace HouseTodoList.Core;

/// <summary>Reads the house from storage.</summary>
public interface IHouseRepository
{
    /// <summary>Gets the one house.</summary>
    Task<House> GetHouseAsync(CancellationToken cancellationToken = default);
}
