#if UPSTREAM
namespace LiteDbParity.Upstream;
#else
namespace LiteDbParity.Current;
#endif

using System.Reflection;

/// <summary>
/// Both libraries choose skip list levels with a process wide Random(RANDOMIZER_SEED) instance, so the physical
/// layout (and the order of duplicate index keys) depends on everything that ran before in the process.
/// Resetting the generator's state before a workload makes runs reproducible and comparable.
/// </summary>
internal static class Determinism
{
    // the value is irrelevant (Debug and Release builds use different seeds), it only has to be the same for both drivers
    private const int RandomizerSeed = 0;

    public static void ResetRandomizer()
    {
        var assembly = typeof(BsonValue).Assembly;
        var type = assembly.GetTypes().Single(t => t.Name == "Randomizer" && t.IsAbstract && t.IsSealed);
        var field = type.GetField("_random", BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new InvalidOperationException("Randomizer._random not found");

        var random = (Random)field.GetValue(null);
        var impl = typeof(Random).GetField("_impl", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException("Random._impl not found");

        lock (random)
        {
            impl.SetValue(random, impl.GetValue(new Random(RandomizerSeed)));
        }
    }
}
