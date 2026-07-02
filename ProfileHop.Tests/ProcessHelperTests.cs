using Xunit;
using System.IO;

namespace ProfileHop.Tests
{
    public class ProcessHelperTests
    {
        [Theory]
        [InlineData("-p Work", "Firefox (Work)")]
        [InlineData("--profile Work", "Firefox (Work)")]
        [InlineData("-profile Work", "Firefox (Work)")]
        [InlineData("-P Work", "Firefox (Work)")]
        [InlineData("--PROFILE Work", "Firefox (Work)")]
        [InlineData("-PROFILE Work", "Firefox (Work)")]
        [InlineData("-p C:\\Profiles\\Work", "Firefox (Work)")]
        [InlineData("-p /Profiles/Work", "Firefox (Work)")]
        [InlineData("-p C:\\Profiles\\Work\\", "Firefox (Work)")]
        [InlineData("-p /Profiles/Work/", "Firefox (Work)")]
        public void BuildDisplayName_WithValidProfileArguments_ReturnsFormattedName(string launchArgs, string expected)
        {
            // Act
            string result = ProcessHelper.BuildDisplayName("Firefox", launchArgs);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(null)]
        [InlineData("-no-remote")]
        [InlineData("-p")]
        [InlineData("--profile")]
        [InlineData("-profile")]
        public void BuildDisplayName_WithInvalidOrMissingProfileArguments_ReturnsOnlyBrowserName(string? launchArgs)
        {
            // Act
            string result = ProcessHelper.BuildDisplayName("Firefox", launchArgs!);

            // Assert
            Assert.Equal("Firefox", result);
        }

        [Fact]
        public void ExtractFirefoxLaunchArguments_ExtractsCorrectArgs()
        {
            // Arrange
            string cmdLine = "\"C:\\Program Files\\Mozilla Firefox\\firefox.exe\" -no-remote -p Work";

            // Act
            string result = ProcessHelper.ExtractFirefoxLaunchArguments(cmdLine);

            // Assert
            Assert.Equal("-p Work", result);
        }

        [Fact]
        public void ExtractFirefoxLaunchArguments_WithEmptyCommandLine_ReturnsEmptyString()
        {
            // Act
            string result = ProcessHelper.ExtractFirefoxLaunchArguments(null);

            // Assert
            Assert.Equal(string.Empty, result);
        }

        [Theory]
        [InlineData("\"C:\\firefox.exe\" -p Work", true, new[] { "-p", "Work" })]
        [InlineData("-p Work", false, new[] { "-p", "Work" })]
        [InlineData("\"C:\\Program Files\\firefox.exe\" --profile \"My Profile\"", true, new[] { "--profile", "My Profile" })]
        [InlineData("--profile \"My Profile\"", false, new[] { "--profile", "My Profile" })]
        public void SplitCommandLine_WithVariousArguments_SplitsCorrectly(string cmdLine, bool isFull, string[] expected)
        {
            // Act
            string[] result = ProcessHelper.SplitCommandLine(cmdLine, isFull);

            // Assert
            Assert.Equal(expected, result);
        }
    }
}
