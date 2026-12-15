namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Preserves DataManage.pas constructor/destructor COM apartment lifetime calls.
/// The return code is intentionally ignored, as in CoInitialize(nil) in the source.
/// </summary>
public interface IDataManageComApartment
{
    void Initialize();
    void Uninitialize();
}

public static class DataManageComApartmentPolicy
{
    /// <summary>
    /// Initializes before running construction and always pairs an initialized apartment
    /// with Uninitialize after destruction, including when construction or destruction throws.
    /// </summary>
    public static T WithLifetime<T>(IDataManageComApartment apartment, Func<T> construct, Action<T> destroy)
    {
        ArgumentNullException.ThrowIfNull(apartment);
        ArgumentNullException.ThrowIfNull(construct);
        ArgumentNullException.ThrowIfNull(destroy);

        apartment.Initialize();
        T instance;
        try
        {
            instance = construct();
        }
        catch
        {
            apartment.Uninitialize();
            throw;
        }

        try
        {
            destroy(instance);
        }
        finally
        {
            apartment.Uninitialize();
        }
        return instance;
    }
}
