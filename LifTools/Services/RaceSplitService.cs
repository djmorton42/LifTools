using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using LifTools.Models;

namespace LifTools.Services;

public class SplitResult
{
    public string OriginalFilePath { get; set; } = string.Empty;
    public string NewFilePath { get; set; } = string.Empty;
    public string OriginalContent { get; set; } = string.Empty;
    public string NewContent { get; set; } = string.Empty;
}

// A split writes the files that FinishLynx would have written for the two races.
// Each line is the line from the original file. Only the fields that the split changes are replaced:
// the place, the lane in the new race, and the race number in the header of the new race.
public class RaceSplitService
{
    public const string BackupFolderName = "originals";

    // FinishLynx writes UTF-8 without a byte order mark, with CRLF after each line.
    private static readonly Encoding LifEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    private const string LifLineEnding = "\r\n";

    public SplitResult GenerateSplitContent(
        Race originalRace,
        List<Racer> selectedRacers,
        string newRaceNumber,
        string originalFilePath)
    {
        if (originalRace == null) throw new ArgumentNullException(nameof(originalRace));
        if (selectedRacers == null) throw new ArgumentNullException(nameof(selectedRacers));
        if (string.IsNullOrEmpty(originalFilePath)) throw new ArgumentException("Original file path cannot be null or empty", nameof(originalFilePath));
        if (string.IsNullOrEmpty(newRaceNumber)) throw new ArgumentException("New race number cannot be null or empty", nameof(newRaceNumber));

        var directory = Path.GetDirectoryName(originalFilePath) ?? string.Empty;
        var originalFileName = Path.GetFileName(originalFilePath);
        var fileNameWithoutExtension = Path.GetFileNameWithoutExtension(originalFileName);
        var extension = Path.GetExtension(originalFileName);

        // Extract race number from filename (e.g., "21B-1-01" -> "21B")
        var currentRaceNumber = fileNameWithoutExtension.Split('-')[0];

        var remainingRacers = originalRace.Racers.Except(selectedRacers).ToList();

        // FinishLynx writes the race number without leading zeros in the header: 05F-1-01.lif has "5F".
        var newHeader = ReplaceFirstFields(originalRace.RaceInfo.Line, newRaceNumber.TrimStart('0'));

        return new SplitResult
        {
            OriginalFilePath = Path.Combine(directory, $"{currentRaceNumber}-1-01{extension}"),
            NewFilePath = Path.Combine(directory, $"{newRaceNumber}-1-01{extension}"),
            OriginalContent = GenerateRaceContent(originalRace.RaceInfo.Line, remainingRacers, renumberLanes: false),
            NewContent = GenerateRaceContent(newHeader, selectedRacers, renumberLanes: true)
        };
    }

    public async Task<(string originalFilePath, string newFilePath, string backupFilePath)> SplitRaceAsync(
        Race originalRace,
        List<Racer> selectedRacers,
        string newRaceNumber,
        string originalFilePath)
    {
        var result = GenerateSplitContent(originalRace, selectedRacers, newRaceNumber, originalFilePath);

        // FinishLynx leaves one file per race in the folder. So the selected file moves to a subfolder.
        var backupFilePath = GetBackupFilePath(originalFilePath);

        Directory.CreateDirectory(Path.GetDirectoryName(backupFilePath)!);
        File.Move(originalFilePath, backupFilePath);

        await File.WriteAllTextAsync(result.OriginalFilePath, result.OriginalContent, LifEncoding);
        await File.WriteAllTextAsync(result.NewFilePath, result.NewContent, LifEncoding);

        return (result.OriginalFilePath, result.NewFilePath, backupFilePath);
    }

    // originals/18B-1-01.lif, then originals/18B-1-01_2.lif, 18B-1-01_3.lif, ...
    // A race can be split more than once. Every earlier version is kept.
    public static string GetBackupFilePath(string originalFilePath)
    {
        var backupDirectory = Path.Combine(Path.GetDirectoryName(originalFilePath) ?? string.Empty, BackupFolderName);
        var name = Path.GetFileNameWithoutExtension(originalFilePath);
        var extension = Path.GetExtension(originalFilePath);

        var backupFilePath = Path.Combine(backupDirectory, name + extension);
        for (var number = 2; File.Exists(backupFilePath); number++)
        {
            backupFilePath = Path.Combine(backupDirectory, $"{name}_{number}{extension}");
        }
        return backupFilePath;
    }

    private static string GenerateRaceContent(string header, List<Racer> racers, bool renumberLanes)
    {
        // Numeric places first (by place), then codes such as DNF and DNS (alphabetically).
        var ordered = racers
            .OrderBy(r => r.Position.IsNumeric ? 0 : 1)
            .ThenBy(r => r.Position.IsNumeric ? int.Parse(r.Position.Value) : 0)
            .ThenBy(r => r.Position.Value, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var lines = new List<string> { header };
        for (var i = 0; i < ordered.Count; i++)
        {
            var racer = ordered[i];
            var place = racer.Position.IsNumeric ? NewPlace(racer, ordered) : racer.Position.Value;
            var lane = renumberLanes ? (i + 1).ToString() : null;
            lines.Add(ReplaceFirstFields(racer.Line, place, null, lane));
        }

        return string.Concat(lines.Select(line => line + LifLineEnding));
    }

    // 1 + the number of racers placed ahead. Tied racers keep the same place: 1, 2, 2, 4.
    private static string NewPlace(Racer racer, List<Racer> racers)
    {
        var place = int.Parse(racer.Position.Value);
        return (1 + racers.Count(r => r.Position.IsNumeric && int.Parse(r.Position.Value) < place)).ToString();
    }

    // Replaces the first fields of a line. A null value keeps the field.
    // FinishLynx never quotes the race number, place, ID or lane, so a split on commas is safe.
    private static string ReplaceFirstFields(string line, params string?[] values)
    {
        var fields = line.Split(',', values.Length + 1);
        for (var i = 0; i < values.Length && i < fields.Length; i++)
        {
            fields[i] = values[i] ?? fields[i];
        }
        return string.Join(",", fields);
    }
}
