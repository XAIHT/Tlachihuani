using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

// Capture using the operator's installed reader, including its validation and slot selection.
// Loading these types does not run HandGI's entry point, camera or window actions.
if (args.Length != 3)
    throw new ArgumentException("Expected the installed HandGI directory, a snapshot of its data, and the output path.");
string appDirectory = Path.GetFullPath(args[0]);
string dataDirectory = Path.GetFullPath(args[1]);
AssemblyLoadContext.Default.Resolving += (context, name) =>
{
    string candidate = Path.Combine(appDirectory, name.Name + ".dll");
    return File.Exists(candidate) ? context.LoadFromAssemblyPath(candidate) : null;
};
var app = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(appDirectory, "Tlachihuani.HandGI.dll"));
var core = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(appDirectory, "Tlachihuani.HandGI.Core.dll"));
var libraryType = app.GetType("HandGI.App.GestureLibrary", throwOnError: true)!;
const BindingFlags members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
string libraryPath = Path.Combine(dataDirectory, "gestures.library.json");
var library = Activator.CreateInstance(libraryType, members, null, [libraryPath], null)!;
var loadProblem = (string?)libraryType.GetProperty("LastLoadProblem", members)!.GetValue(library);
var list = libraryType.GetProperty("Items", members)!;
var gestures = JsonSerializer.SerializeToElement(list.GetValue(library), list.PropertyType);
if (loadProblem is not null)
{
    // A recovered valid library can be deliberately empty. The installed reader sets latestSlot
    // only when it has verified the chosen slot's checksum, revision and gesture definitions.
    bool recovered = libraryType.GetField("latestSlot", members)?.GetValue(library) is 0 or 1;
    bool migrated = !File.Exists(libraryPath + ".slot-a") && !File.Exists(libraryPath + ".slot-b")
        && gestures.GetArrayLength() > 0;
    if (!recovered && !migrated)
        throw new InvalidDataException("Could not recover the installed gesture library: " + loadProblem);
    Console.Error.WriteLine("HandGI recovered saved gestures: " + loadProblem);
}

var profileType = core.GetType("HandGI.Core.Gestures.GestureProfile", throwOnError: true)!;
var loadProfile = profileType.GetMethod("Load", BindingFlags.Static | BindingFlags.Public, [typeof(string)])!;
var profiles = new SortedDictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);
string profileDirectory = Path.Combine(dataDirectory, "profiles");
if (Directory.Exists(profileDirectory))
{
    foreach (string file in Directory.EnumerateFiles(profileDirectory, "*.json"))
    {
        try
        {
            object profile = loadProfile.Invoke(null, [file])!;
            var effective = JsonSerializer.SerializeToNode(profile, profileType)!.AsObject();
            // Version 1 migration initializes this timestamp to the current time. The master
            // preserves its original value when one existed; it does not affect recognition.
            effective.Remove("ModifiedUtc");
            profiles.Add(Path.GetFileName(file), effective);
        }
        catch (TargetInvocationException ex)
        {
            throw new InvalidDataException($"HandGI could not load profile {Path.GetFileName(file)}: {ex.InnerException?.Message}", ex.InnerException);
        }
    }
}

var modelCatalog = core.GetType("HandGI.Core.Engine.ModelCatalog", throwOnError: true)!;
var modelList = modelCatalog.GetProperty("All", BindingFlags.Static | BindingFlags.Public)!;
var models = JsonSerializer.SerializeToElement(modelList.GetValue(null), modelList.PropertyType);

var type = core.GetType("HandGI.Core.Engine.AppSettings", throwOnError: true)!;
var codec = new JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } };
string path = Path.Combine(dataDirectory, "settings.json");
object settings = File.Exists(path)
    ? JsonSerializer.Deserialize(File.ReadAllText(path), type, codec) ?? throw new InvalidDataException(path)
    : Activator.CreateInstance(type)!;
var result = new { Gestures = gestures, Settings = JsonSerializer.SerializeToElement(settings, type, codec),
    EffectiveProfiles = profiles, ModelCatalog = models };
File.WriteAllBytes(args[2], JsonSerializer.SerializeToUtf8Bytes(result));
