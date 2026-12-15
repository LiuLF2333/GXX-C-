using System.Reflection;
using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.Engine;

namespace GameOfGeeM2.CSharp.ClientHge.Readiness;

/// <summary>
/// Inspects the managed assemblies for concrete client hosts without invoking
/// native libraries, opening sockets, or substituting fake render/game services.
/// </summary>
public static class ClientHostReadiness
{
    public static IReadOnlyList<string> FindMissingComponents(IEnumerable<Assembly> assemblies)
    {
        ArgumentNullException.ThrowIfNull(assemblies);
        var types = assemblies
            .Where(static assembly => assembly is not null)
            .SelectMany(GetLoadableTypes)
            .ToArray();

        var missing = new List<string>();
        RequireImplementation<IClientMainHost>("WinForms client main host / message loop", types, missing);
        RequireImplementation<IClientActorRuntime>("client actor runtime (map, scene, images, audio)", types, missing);
        RequireImplementation<IActorCanvas>("HGE canvas/device renderer", types, missing);
        RequireImplementation<IActorMap>("live game map adapter", types, missing);
        RequireImplementation<IActorScene>("live play-scene/effect-list adapter", types, missing);
        RequireImplementation<IActorImageLibrary>("game image-library/resource host", types, missing);
        // ClientActorAudioAdapter is deliberately only a set of injected
        // delegates. Its existence does not mean the audio backend is bound.
        missing.Add("client audio provider bindings for indexed/named/global sounds (BASS remains excluded)");

        return missing;
    }

    public static string FormatReport(IEnumerable<string> missingComponents)
    {
        ArgumentNullException.ThrowIfNull(missingComponents);
        var missing = missingComponents.ToArray();
        if (missing.Length == 0)
            return "All required host components are present. This diagnostic target does not launch the game client.";

        return "The C# Client-HGE port is not ready to launch. No game loop was started.\n\n" +
               "Missing deployment components:\n" +
               string.Join("\n", missing.Select(static component => "  • " + component)) +
               "\n\nThis executable is a readiness diagnostic, not a playable client. " +
               "It does not load native plug-ins, connect to servers, or initialize a substitute renderer.";
    }

    private static void RequireImplementation<TContract>(string description, IReadOnlyList<Type> types, ICollection<string> missing)
    {
        var contract = typeof(TContract);
        bool implemented = types.Any(type =>
            type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters && contract.IsAssignableFrom(type));
        if (!implemented) missing.Add(description);
    }

    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try { return assembly.GetTypes(); }
        catch (ReflectionTypeLoadException exception) { return exception.Types.OfType<Type>(); }
    }
}
