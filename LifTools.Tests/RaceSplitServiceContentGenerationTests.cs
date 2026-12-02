using System;
using System.Collections.Generic;
using System.Linq;
using LifTools.Models;
using LifTools.Services;
using Xunit;

namespace LifTools.Tests;

public class RaceSplitServiceContentGenerationTests
{
    [Fact]
    public void GenerateSplitContent_ShouldGenerateCorrectContentWithoutFileIO()
    {
        // Arrange
        var service = new RaceSplitService();
        var originalRace = CreateTestRace();
        var selectedRacers = originalRace.Racers.Take(2).ToList();
        var newRaceNumber = "21C";
        var originalFilePath = "21B-1-01.lif";

        // Act - No file I/O, just content generation
        var result = service.GenerateSplitContent(originalRace, selectedRacers, newRaceNumber, originalFilePath);

        // Assert - Verify file paths
        Assert.Contains("21B-1-01.lif", result.OriginalFilePath);
        Assert.Contains("21C-1-01.lif", result.NewFilePath);

        // Assert - Verify content is generated correctly
        Assert.NotEmpty(result.OriginalContent);
        Assert.NotEmpty(result.NewContent);

        // Assert - Verify content structure
        var originalLines = result.OriginalContent.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        var newLines = result.NewContent.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        // Should have race info + remaining racers
        Assert.Equal(3, originalLines.Length); // 1 race info + 2 remaining racers
        Assert.Equal(3, newLines.Length); // 1 race info + 2 selected racers

        // Verify race info lines
        Assert.Equal("21B,1,1,Test Event,,,,,,,10:00:00", originalLines[0]);
        Assert.Equal("21C,1,1,Test Event,,,,,,,10:00:00", newLines[0]);

        // Verify racer content
        Assert.Contains(originalLines, line => line.StartsWith("1,3,3,Third"));
        Assert.Contains(originalLines, line => line.StartsWith("2,4,4,Fourth"));
        Assert.Contains(newLines, line => line.StartsWith("1,1,1,First"));
        Assert.Contains(newLines, line => line.StartsWith("2,2,2,Second"));
    }

    [Fact]
    public void GenerateSplitContent_ShouldPreserveOriginalLaneNumbers()
    {
        // Arrange
        var service = new RaceSplitService();
        var originalRace = CreateTestRace();
        var selectedRacers = originalRace.Racers.Where(r => r.RacerId == 1).ToList(); // Select only first racer
        var newRaceNumber = "21C";
        var originalFilePath = "21B-1-01.lif";

        // Act
        var result = service.GenerateSplitContent(originalRace, selectedRacers, newRaceNumber, originalFilePath);

        // Assert - Original file should preserve lane numbers
        var originalLines = result.OriginalContent.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Contains(originalLines, line => line.StartsWith("1,2,2,Second")); // Position 1, Lane 2 (original)
        Assert.Contains(originalLines, line => line.StartsWith("2,3,3,Third")); // Position 2, Lane 3 (original)
        Assert.Contains(originalLines, line => line.StartsWith("3,4,4,Fourth")); // Position 3, Lane 4 (original)

        // Assert - New file should renumber lanes
        var newLines = result.NewContent.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Contains(newLines, line => line.StartsWith("1,1,1,First")); // Position 1, Lane 1 (renumbered)
    }

    [Fact]
    public void GenerateSplitContent_ShouldPreserveAlphaCodesInOriginalFile()
    {
        // Arrange
        var service = new RaceSplitService();
        var originalRace = CreateRaceWithAlphaCodes();
        var selectedRacers = originalRace.Racers.Where(r => r.RacerId == 1 || r.RacerId == 2).ToList(); // Select numeric racers
        var newRaceNumber = "21C";
        var originalFilePath = "21B-1-01.lif";

        // Act
        var result = service.GenerateSplitContent(originalRace, selectedRacers, newRaceNumber, originalFilePath);

        // Assert - Alpha codes should remain unchanged in original file
        var originalLines = result.OriginalContent.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Contains(originalLines, line => line.StartsWith("1,3,3,Third")); // Position 1, Lane 3 (original)
        Assert.Contains(originalLines, line => line.StartsWith("2,4,4,Fourth")); // Position 2, Lane 4 (original)
        Assert.Contains(originalLines, line => line.StartsWith("DNS,5,5,DNS")); // DNS should remain DNS
        Assert.Contains(originalLines, line => line.StartsWith("DNF,6,6,DNF")); // DNF should remain DNF
    }

    [Fact]
    public void GenerateSplitContent_ShouldPreserveAlphaCodesInNewFile()
    {
        // Arrange
        var service = new RaceSplitService();
        var originalRace = CreateRaceWithAlphaCodes();
        var selectedRacers = originalRace.Racers.Where(r => r.RacerId == 5 || r.RacerId == 6).ToList(); // Select alpha code racers
        var newRaceNumber = "21C";
        var originalFilePath = "21B-1-01.lif";

        // Act
        var result = service.GenerateSplitContent(originalRace, selectedRacers, newRaceNumber, originalFilePath);

        // Assert - Alpha codes should remain unchanged in new file
        var newLines = result.NewContent.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Contains(newLines, line => line.StartsWith("DNS,5,2,DNS")); // DNS should remain DNS, lane renumbered
        Assert.Contains(newLines, line => line.StartsWith("DNF,6,1,DNF")); // DNF should remain DNF, lane renumbered
    }

    [Fact]
    public void GenerateSplitContent_ShouldPreserveAlphaCodesWhenMixedWithNumericRacers()
    {
        // Arrange
        var service = new RaceSplitService();
        var originalRace = CreateRaceWithAlphaCodes();
        var selectedRacers = originalRace.Racers.Where(r => r.RacerId == 1 || r.RacerId == 5).ToList(); // Select one numeric, one alpha
        var newRaceNumber = "21C";
        var originalFilePath = "21B-1-01.lif";

        // Act
        var result = service.GenerateSplitContent(originalRace, selectedRacers, newRaceNumber, originalFilePath);

        // Assert - Mixed selection should preserve alpha codes
        var newLines = result.NewContent.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Contains(newLines, line => line.StartsWith("1,1,1,First")); // Numeric position renumbered
        Assert.Contains(newLines, line => line.StartsWith("DNS,5,2,DNS")); // Alpha code preserved, lane renumbered

        var originalLines = result.OriginalContent.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Contains(originalLines, line => line.StartsWith("1,2,2,Second")); // Numeric position renumbered
        Assert.Contains(originalLines, line => line.StartsWith("2,3,3,Third")); // Numeric position renumbered
        Assert.Contains(originalLines, line => line.StartsWith("3,4,4,Fourth")); // Numeric position renumbered
        Assert.Contains(originalLines, line => line.StartsWith("DNF,6,6,DNF")); // Alpha code preserved
    }

    private Race CreateRaceWithAlphaCodes()
    {
        var lines = TestRaceLines();
        lines.Add("DNS,5,5,DNS,DNS,Club5,,L005,,,,,,,,,,");
        lines.Add("DNF,6,6,DNF,DNF,Club6,,L006,,,,,,,,,,");
        return Parse(lines);
    }

    private Race CreateTestRace() => Parse(TestRaceLines());

    // FinishLynx lines for 4 racers: place i, ID i, lane i.
    private List<string> TestRaceLines()
    {
        var lines = new List<string> { "21B,1,1,Test Event,,,,,,,10:00:00" };
        for (int i = 1; i <= 4; i++)
        {
            lines.Add($"{i},{i},{i},{GetOrdinalName(i)},Name{i},Club{i},5{i}.000,L{i:D3},,,,,,,,,,");
        }
        return lines;
    }

    private static Race Parse(List<string> lines) =>
        new LifParserService(new StaticDataProvider(lines)).ParseRaceAsync().GetAwaiter().GetResult();

    private string GetOrdinalName(int number)
    {
        return number switch
        {
            1 => "First",
            2 => "Second", 
            3 => "Third",
            4 => "Fourth",
            _ => $"Racer{number}"
        };
    }
}
