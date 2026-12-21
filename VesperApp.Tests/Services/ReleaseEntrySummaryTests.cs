using VesperApp.Services;
using Xunit;

namespace VesperApp.Tests.Services
{
    public class ReleaseEntrySummaryTests
    {
        [Theory]
        [InlineData(null, "")]
        [InlineData("", "")]
        [InlineData("  \n\n", "")]
        [InlineData("One line", "One line")]
        [InlineData("\n  Title line  \r\n\r\n- detail one\n- detail two", "Title line")]
        public void The_list_shows_the_first_non_empty_line_of_the_notes(string? notes, string expected)
        {
            Assert.Equal(expected, new ReleaseEntry { Description = notes }.Summary);
        }
    }
}
