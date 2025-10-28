// Models/StationRequestCreateViewModel.cs
using System.ComponentModel.DataAnnotations;

namespace PlugGo.Models
{
    public class StationRequestCreateViewModel
    {
        [Required, Display(Name = "Име на станцията")]
        public string Name { get; set; } = "";

        [Display(Name = "Адрес")]
        public string? Address { get; set; }   // попълва се автоматично от картата (може да се редактира)

        [Required] public double Lat { get; set; }   // скрити полета – idват от картата
        [Required] public double Lng { get; set; }

        [Display(Name = "Описание")]
        public string? Description { get; set; }

        [Display(Name = "Типове конектори (CSV)")]
        public string? ConnectorTypesCsv { get; set; }

        [Display(Name = "Работно време")]
        public string? OpeningHours { get; set; }

        [Display(Name = "Снимки на станцията")]
        public List<IFormFile>? Photos { get; set; }
    }
}
