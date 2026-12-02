using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LifTools.Models;
using LifTools.ViewModels;
using Xunit;

namespace LifTools.Tests;

public class SplitDialogViewModelTests
{
    [Fact]
    public void SplitDialogViewModel_ShouldShowOnlyFileNamesNotPaths()
    {
        // Arrange
        var selectedRacers = new List<Racer>
        {
            new Racer { Position = new Position("1"), FirstName = "John", LastName = "Doe" },
            new Racer { Position = new Position("2"), FirstName = "Jane", LastName = "Smith" }
        };

        var originalRace = new Race
        {
            RaceInfo = new RaceInfo { RaceNumber = "21B" },
            Racers = selectedRacers.Concat(new[]
            {
                new Racer { Position = new Position("3"), FirstName = "Bob", LastName = "Johnson" }
            }).ToList()
        };

        var originalFilePath = Path.Combine("C:", "Users", "Test", "Documents", "21B-1-01.lif");
        var viewModel = new SplitDialogViewModel(selectedRacers, originalRace, originalFilePath);

        // Act
        viewModel.NewRaceNumber = "21C";

        // Assert
        Assert.Equal("21B-1-01.lif", viewModel.OriginalFileName);
        Assert.Equal("21C-1-01.lif", viewModel.NewFileName);
        Assert.Equal(Path.Combine("originals", "21B-1-01.lif"), viewModel.BackupFileName);
        
        // Verify no path separators are included
        Assert.DoesNotContain(Path.DirectorySeparatorChar.ToString(), viewModel.OriginalFileName);
        Assert.DoesNotContain(Path.DirectorySeparatorChar.ToString(), viewModel.NewFileName);
        Assert.DoesNotContain(Path.AltDirectorySeparatorChar.ToString(), viewModel.OriginalFileName);
        Assert.DoesNotContain(Path.AltDirectorySeparatorChar.ToString(), viewModel.NewFileName);
    }

    [Fact]
    public void SplitDialogViewModel_WhenBackupExists_ShouldShowNextBackupName()
    {
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(Path.Combine(folder, "originals"));
        File.WriteAllText(Path.Combine(folder, "originals", "21B-1-01.lif"), "earlier split");
        try
        {
            var selectedRacers = new List<Racer> { new Racer { Position = new Position("1") } };
            var originalRace = new Race
            {
                RaceInfo = new RaceInfo { RaceNumber = "21B" },
                Racers = selectedRacers.Concat(new[] { new Racer { Position = new Position("2") } }).ToList()
            };
            var viewModel = new SplitDialogViewModel(selectedRacers, originalRace, Path.Combine(folder, "21B-1-01.lif"));

            viewModel.NewRaceNumber = "21C";

            Assert.Equal(Path.Combine("originals", "21B-1-01_2.lif"), viewModel.BackupFileName);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void SplitDialogViewModel_WithEmptyNewRaceNumber_ShouldShowEmptyFileNames()
    {
        // Arrange
        var selectedRacers = new List<Racer>
        {
            new Racer { Position = new Position("1"), FirstName = "John", LastName = "Doe" }
        };

        var originalRace = new Race
        {
            RaceInfo = new RaceInfo { RaceNumber = "21B" },
            Racers = selectedRacers
        };

        var originalFilePath = "21B-1-01.lif";
        var viewModel = new SplitDialogViewModel(selectedRacers, originalRace, originalFilePath);

        // Act
        viewModel.NewRaceNumber = "";

        // Assert
        Assert.Equal(string.Empty, viewModel.OriginalFileName);
        Assert.Equal(string.Empty, viewModel.NewFileName);
        Assert.Equal(string.Empty, viewModel.BackupFileName);
    }
}
