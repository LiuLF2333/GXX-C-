using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string label)
{
    if (!condition) throw new InvalidOperationException(label);
}

var events = new List<string>();
var apartment = new FakeApartment(events);
var result = DataManageComApartmentPolicy.WithLifetime(apartment,
    () => { events.Add("construct"); return 42; },
    value => { Check(value == 42, "destroy receives constructed instance"); events.Add("destroy"); });
Check(result == 42, "returns constructed instance after destruction");
Check(events.SequenceEqual(new[] { "initialize", "construct", "destroy", "uninitialize" }), "normal lifecycle order");

events.Clear();
try
{
    DataManageComApartmentPolicy.WithLifetime<int>(apartment,
        () => { events.Add("construct"); throw new ApplicationException("construct"); },
        _ => events.Add("destroy"));
    throw new InvalidOperationException("construction exception should propagate");
}
catch (ApplicationException ex) when (ex.Message == "construct") { }
Check(events.SequenceEqual(new[] { "initialize", "construct", "uninitialize" }), "construction failure is paired without destroy");

events.Clear();
try
{
    DataManageComApartmentPolicy.WithLifetime(apartment,
        () => { events.Add("construct"); return 7; },
        _ => { events.Add("destroy"); throw new ApplicationException("destroy"); });
    throw new InvalidOperationException("destruction exception should propagate");
}
catch (ApplicationException ex) when (ex.Message == "destroy") { }
Check(events.SequenceEqual(new[] { "initialize", "construct", "destroy", "uninitialize" }), "destruction failure still uninitializes");

Console.WriteLine("DataManage COM apartment lifetime checks passed.");

sealed class FakeApartment(List<string> events) : IDataManageComApartment
{
    public void Initialize() => events.Add("initialize");
    public void Uninitialize() => events.Add("uninitialize");
}
