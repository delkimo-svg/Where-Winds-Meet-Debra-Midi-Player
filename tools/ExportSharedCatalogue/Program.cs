using WhereWindsMeetMidiPlayer.Infrastructure;
using WhereWindsMeetMidiPlayer.Services;

if (args.Length < 1)
{
    Console.WriteLine("Export your Discord catalogue for all players (no bot needed for them).");
    Console.WriteLine();
    Console.WriteLine("Usage:");
    Console.WriteLine("  ExportSharedCatalogue <output-folder> [--config <discord-catalogue.json>]");
    Console.WriteLine();
    Console.WriteLine("Reads the bot token from --config (the maintainer's discord-catalogue.json, never shipped),");
    Console.WriteLine("or from discord-credentials.dat in %AppData%\\WhereWindsMeetMidiPlayer\\.");
    Console.WriteLine("Run it again on the same folder to add new songs only.");
    Console.WriteLine();
    Console.WriteLine("Output:");
    Console.WriteLine("  <folder>\\shared-catalogue.json");
    Console.WriteLine("  <folder>\\catalogue-pack\\  (all .mid files)");
    Console.WriteLine();
    Console.WriteLine("Ship that folder with the player (see SHARED_CATALOGUE.md).");
    return 1;
}

DiscordCredentials? creds;
var configIndex = Array.IndexOf(args, "--config");
if (configIndex >= 0)
{
    if (configIndex + 1 >= args.Length || !File.Exists(args[configIndex + 1]))
    {
        Console.Error.WriteLine("--config needs the path of an existing discord-catalogue.json.");
        return 1;
    }

    creds = System.Text.Json.JsonSerializer.Deserialize<DiscordCredentials>(
        File.ReadAllText(args[configIndex + 1]),
        new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
}
else
{
    creds = DiscordCredentialStore.Load();
}

if (creds is null || string.IsNullOrWhiteSpace(creds.BotToken))
{
    Console.Error.WriteLine("No Discord bot token found. Pass --config <discord-catalogue.json>.");
    return 1;
}

if (!ulong.TryParse(creds.GuildId, out var guildId))
{
    Console.Error.WriteLine("Invalid Guild ID in credentials.");
    return 1;
}

ulong? categoryId = null;
if (!string.IsNullOrWhiteSpace(creds.CategoryChannelId) &&
    ulong.TryParse(creds.CategoryChannelId, out var cat))
    categoryId = cat;

var outputDir = Path.GetFullPath(args[0]);
Directory.CreateDirectory(outputDir);

var exporter = new SharedCatalogueExporter();
var progress = new Progress<string>(msg => Console.WriteLine(msg));

try
{
    await exporter.ExportAsync(
        creds.BotToken,
        guildId,
        categoryId,
        outputDir,
        progress);

    Console.WriteLine();
    Console.WriteLine("Success. Commit and push this folder to the public catalogue repository:");
    Console.WriteLine($"  {outputDir}");
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}
