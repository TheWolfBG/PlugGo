using System.Collections.Generic;
using PlugGo.Models.AiAssistant;
using Xunit;

namespace PlugGo.Tests.Services
{
    public class AiConnectorParserTests
    {
        [Fact]
        public void ParseCsv_WhenCsvIsNull_ReturnsEmptyList()
        {
            var result = AiConnectorParser.ParseCsv(null);

            Assert.NotNull(result);
            Assert.Empty(result);
        }

        [Fact]
        public void ParseCsv_WhenCsvIsEmpty_ReturnsEmptyList()
        {
            var result = AiConnectorParser.ParseCsv("");

            Assert.NotNull(result);
            Assert.Empty(result);
        }

        [Fact]
        public void ParseCsv_WhenCsvHasValues_ReturnsTrimmedItems()
        {
            var result = AiConnectorParser.ParseCsv(" Type2 , CCS , CHAdeMO ");

            Assert.Equal(3, result.Count);
            Assert.Equal("Type2", result[0]);
            Assert.Equal("CCS", result[1]);
            Assert.Equal("CHAdeMO", result[2]);
        }

        [Fact]
        public void ParseCsv_WhenCsvHasDuplicateValues_RemovesDuplicatesCaseInsensitive()
        {
            var result = AiConnectorParser.ParseCsv("CCS, ccs, Type2, TYPE2, CHAdeMO");

            Assert.Equal(3, result.Count);
            Assert.Contains("CCS", result);
            Assert.Contains("Type2", result);
            Assert.Contains("CHAdeMO", result);
        }

        [Fact]
        public void ParseCsv_WhenCsvHasEmptyEntries_IgnoresThem()
        {
            var result = AiConnectorParser.ParseCsv("CCS, , , Type2 ,, CHAdeMO");

            Assert.Equal(3, result.Count);
        }
    }
}