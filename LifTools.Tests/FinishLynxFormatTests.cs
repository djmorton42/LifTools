using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using LifTools.Models;
using LifTools.Services;
using Xunit;

namespace LifTools.Tests;

// A split writes files that are the same as the files FinishLynx would write for each race.
public class FinishLynxFormatTests : IDisposable
{
    private const string Header18B = "18B,1,1,Open Women B (1000 111M) Final,,,,,,,14:25:33.4364";

    private readonly RaceSplitService _service = new();
    private readonly string _folder;
    private readonly string _realFile = Path.Combine("..", "..", "..", "..", "etc", "18B-1-01.lif");

    public FinishLynxFormatTests()
    {
        _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    private async Task<(string RemainingPath, string NewPath)> SplitText(string fileName, string content, string newRace, params string[] selectedIds)
    {
        var path = Path.Combine(_folder, fileName);
        await File.WriteAllBytesAsync(path, Encoding.UTF8.GetBytes(content));
        return await Split(path, newRace, selectedIds);
    }

    private async Task<(string RemainingPath, string NewPath)> Split(string path, string newRace, params string[] selectedIds)
    {
        var race = await new LifParserService(new FileDataProvider(path)).ParseRaceAsync();
        var selected = race.Racers.Where(r => selectedIds.Contains(r.RacerId.ToString())).ToList();
        var (remaining, created, _) = await _service.SplitRaceAsync(race, selected, newRace, path);
        return (remaining, created);
    }

    private static string Lif(params string[] lines) => string.Concat(lines.Select(l => l + "\r\n"));

    private static async Task<string> ReadExact(string path) => Encoding.UTF8.GetString(await File.ReadAllBytesAsync(path));

    [Fact]
    public async Task Split_OfLastPlace_LeavesTheFinishLynxFileWithoutThatLine()
    {
        var original = await File.ReadAllBytesAsync(_realFile);
        var path = Path.Combine(_folder, "18B-1-01.lif");
        await File.WriteAllBytesAsync(path, original);

        var (remainingPath, _) = await Split(path, "18C", "440"); // Flores, place 6

        var expected = string.Concat(Encoding.UTF8.GetString(original)
            .Split("\r\n").SkipLast(1).Where(l => !l.StartsWith("6,440,")).Select(l => l + "\r\n"));
        Assert.Equal(Encoding.UTF8.GetBytes(expected), await File.ReadAllBytesAsync(remainingPath));
    }

    [Fact]
    public async Task Split_WritesBothRacesAsFinishLynxWould()
    {
        var path = Path.Combine(_folder, "18B-1-01.lif");
        File.Copy(_realFile, path);

        var (remainingPath, newPath) = await Split(path, "18C", "392", "116"); // King (1st, lane 5), Watson (3rd, lane 6)

        Assert.Equal(Lif(
            Header18B,
            "1,177,2,Wright,Maria,Ottawa,1:57.058,,1.165,,\"18.489 (18.489),31.286 (12.797),43.880 (12.594),56.948 (13.068),1:09.353 (12.405),1:21.440 (12.087),1:46.439 (24.999),1:57.058 (10.619),1:59.394 (2.337)\",14:25:33.437,,,,1.165,1.165,",
            "2,303,4,Stewart,Brooklyn,Gloucester,1:58.433,,0.982,,\"3.130 (3.130),18.992 (15.862),1:58.433 (1:39.441),2:22.368 (23.936)\",14:25:33.437,,,,0.982,0.982,",
            "3,274,1,Cox,Paisley,Ottawa,1:59.090,,0.657,,\"18.629 (18.629),31.533 (12.904),44.101 (12.568),57.282 (13.181),1:09.858 (12.576),1:22.489 (12.631),1:35.337 (12.848),1:48.496 (13.159),1:59.090 (10.594)\",14:25:33.437,,,,0.657,0.657,",
            "4,440,3,Flores,Evelyn,Kingston,1:59.225,,0.135,,\"18.854 (18.854),31.641 (12.787),44.304 (12.663),1:22.134 (37.830),1:59.225 (37.091),2:01.556 (2.332),2:23.280 (21.724),2:37.359 (14.079)\",14:25:33.437,,,,0.135,0.135,"),
            await ReadExact(remainingPath));
        Assert.Equal(Lif(
            "18C,1,1,Open Women B (1000 111M) Final,,,,,,,14:25:33.4364",
            "1,392,1,King,Sofia,Ottawa,1:55.893,,1:55.893,,\"3.106 (3.106),1:09.119 (1:06.013),1:55.893 (46.774),2:20.991 (25.099)\",14:25:33.437,,,,1:55.893,1:55.893,",
            "2,116,2,Watson,Mila,Barrie,1:57.451,,0.393,,\"3.374 (3.374),56.498 (53.124),1:08.703 (12.205),1:46.710 (38.007),1:57.451 (10.741),2:20.491 (23.041)\",14:25:33.437,,,,0.393,0.393,"),
            await ReadExact(newPath));
    }

    [Fact]
    public async Task Split_KeepsTimesUnderOneMinuteAsWritten()
    {
        var (remainingPath, newPath) = await SplitText("3A-1-01.lif", Lif(
            "3A,1,1,500m,,,,,,,9:00:00.0000",
            "1,11,1,One,A,Club,42.206,,42.206,,,9:00:00.000,,,,42.206,42.206,",
            "2,22,2,Two,B,Club,43.5,,1.294,,,9:00:00.000,,,,1.294,1.294,"), "3B", "22");

        Assert.Contains("1,11,1,One,A,Club,42.206,,42.206,", await ReadExact(remainingPath));
        Assert.Contains("1,22,1,Two,B,Club,43.5,,1.294,", await ReadExact(newPath));
    }

    [Fact]
    public async Task Split_KeepsIdsThatAreNotNumbers()
    {
        var path = Path.Combine(_folder, "39A-1-01.lif");
        await File.WriteAllBytesAsync(path, Encoding.UTF8.GetBytes(Lif(
            "39A,1,1,Relay,,,,,,,15:00:00.0000",
            "1,ROYALBLUE,1,TEAM ROYAL BLUE,|531|599|,SSO,4:28.845,,4:28.845,,,15:00:00.000,,,,4:28.845,4:28.845,",
            "2,RED,2,TEAM RED,|101|102|,SSO,4:30.000,,1.155,,,15:00:00.000,,,,1.155,1.155,")));
        var race = await new LifParserService(new FileDataProvider(path)).ParseRaceAsync();

        var (remaining, created, _) = await _service.SplitRaceAsync(race, new List<Racer> { race.Racers[1] }, "39B", path);

        Assert.Contains("1,ROYALBLUE,1,TEAM ROYAL BLUE,", await ReadExact(remaining));
        Assert.Contains("1,RED,1,TEAM RED,", await ReadExact(created));
    }

    [Fact]
    public async Task Split_KeepsTiedPlacesTied()
    {
        var path = Path.Combine(_folder, "55A-1-01.lif");
        await File.WriteAllBytesAsync(path, Encoding.UTF8.GetBytes(Lif(
            "55A,1,1,1500m,,,,,,,11:00:00.0000",
            "1,10,1,A,A,Club,2:30.000,,2:30.000,,,11:00:00.000,,,,2:30.000,2:30.000,",
            "2,20,2,B,B,Club,2:31.000,,1.000,,,11:00:00.000,,,,1.000,1.000,",
            "3,30,3,C,C,Club,2:32.000,,1.000,,,11:00:00.000,,,,1.000,1.000,",
            "3,40,4,D,D,Club,2:32.000,,0.000,,,11:00:00.000,,,,0.000,0.000,",
            "5,50,5,E,E,Club,2:33.000,,1.000,,,11:00:00.000,,,,1.000,1.000,")));
        var race = await new LifParserService(new FileDataProvider(path)).ParseRaceAsync();

        var (remaining, _, _) = await _service.SplitRaceAsync(race, race.Racers.Where(r => r.RacerId == 10).ToList(), "55B", path);

        var places = (await File.ReadAllLinesAsync(remaining)).Skip(1).Select(l => l.Split(',')[0]);
        Assert.Equal(new[] { "1", "2", "2", "4" }, places);
    }

    [Theory]
    [InlineData("05F", "5F")]
    [InlineData("18C", "18C")]
    public async Task Split_NewRaceHeader_HasRaceNumberWithoutLeadingZeros(string newRace, string expectedHeaderRace)
    {
        var (remainingPath, newPath) = await SplitText("05E-1-01.lif", Lif(
            "5E,1,1,1000m,,,,,,,10:24:55.1650",
            "1,11,1,One,A,Club,1:40.000,,1:40.000,,,10:24:55.165,,,,1:40.000,1:40.000,",
            "2,22,2,Two,B,Club,1:41.000,,1.000,,,10:24:55.165,,,,1.000,1.000,"), newRace, "22");

        Assert.StartsWith("5E,1,1,1000m,", await ReadExact(remainingPath));
        Assert.StartsWith(expectedHeaderRace + ",1,1,1000m,", await ReadExact(newPath));
        Assert.Equal($"{newRace}-1-01.lif", Path.GetFileName(newPath));
    }

    [Fact]
    public async Task Split_LeavesOneFilePerRaceInFolder()
    {
        var path = Path.Combine(_folder, "18B-1-01.lif");
        File.Copy(_realFile, path);

        await Split(path, "18C", "392", "116");

        Assert.Equal(new[] { "18B-1-01.lif" }, FilesForRace("18B"));
        Assert.Equal(new[] { "18C-1-01.lif" }, FilesForRace("18C"));
    }

    [Fact]
    public async Task Split_KeepsUnchangedOriginalInOriginalsFolder()
    {
        var path = Path.Combine(_folder, "18B-1-01.lif");
        File.Copy(_realFile, path);

        await Split(path, "18C", "392", "116");

        Assert.Equal(await File.ReadAllBytesAsync(_realFile),
            await File.ReadAllBytesAsync(Path.Combine(_folder, "originals", "18B-1-01.lif")));
    }

    [Fact]
    public async Task Split_OfAnAlreadySplitRace_KeepsEveryEarlierVersion()
    {
        var path = Path.Combine(_folder, "18B-1-01.lif");
        File.Copy(_realFile, path);
        await Split(path, "18C", "392", "116");
        var afterFirstSplit = await File.ReadAllBytesAsync(path);

        await Split(path, "18D", "274");

        Assert.Equal(await File.ReadAllBytesAsync(_realFile), await File.ReadAllBytesAsync(Path.Combine(_folder, "originals", "18B-1-01.lif")));
        Assert.Equal(afterFirstSplit, await File.ReadAllBytesAsync(Path.Combine(_folder, "originals", "18B-1-01_2.lif")));
        Assert.Equal(new[] { "18B-1-01.lif" }, FilesForRace("18B"));
    }

    [Fact]
    public async Task Split_WithTwoEarlierBackups_UsesNextFreeNumber()
    {
        var originals = Path.Combine(_folder, "originals");
        Directory.CreateDirectory(originals);
        await File.WriteAllTextAsync(Path.Combine(originals, "18B-1-01.lif"), "first");
        await File.WriteAllTextAsync(Path.Combine(originals, "18B-1-01_2.lif"), "second");
        var path = Path.Combine(_folder, "18B-1-01.lif");
        File.Copy(_realFile, path);

        await Split(path, "18C", "392", "116");

        Assert.Equal("first", await File.ReadAllTextAsync(Path.Combine(originals, "18B-1-01.lif")));
        Assert.Equal("second", await File.ReadAllTextAsync(Path.Combine(originals, "18B-1-01_2.lif")));
        Assert.True(File.Exists(Path.Combine(originals, "18B-1-01_3.lif")));
    }

    private string[] FilesForRace(string race) =>
        Directory.GetFiles(_folder, race + "*.lif").Select(p => Path.GetFileName(p)!).OrderBy(n => n).ToArray();
}
