namespace PlugGo.ViewModels
{
    public class StationFactsVM
    {
        public string? Name { get; set; }
        public string? Address { get; set; }
        public string? Description { get; set; }
        public string? ConnectorTypesCsv { get; set; }
        public dynamic? HoursDynamic { get; set; }
        public List<(string ContentType, byte[] ImageData, string FileName)>? Photos { get; set; }
    }
}
