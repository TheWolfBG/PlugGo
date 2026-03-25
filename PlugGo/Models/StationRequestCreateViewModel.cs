// Models/StationRequestCreateViewModel.cs
using System.ComponentModel.DataAnnotations;

namespace PlugGo.Models
{
    public class StationRequestCreateViewModel
    {
        [Required, Display(Name = "Име на станцията")]
        public string Name { get; set; } = "";

        [Display(Name = "Адрес")]
        public string? Address { get; set; }   

        [Required] public double Lat { get; set; }   
        [Required] public double Lng { get; set; }

        [Display(Name = "Описание")]
        public string? Description { get; set; }

        [Display(Name = "Типове конектори (CSV)")]
        public string? ConnectorTypesCsv { get; set; }

        [Display(Name = "Работно време")]
        public string? OpeningHours { get; set; }

        [Display(Name = "Цена (€/kWh)")]
        [Range(0, 9999.9999, ErrorMessage = "Цената трябва да е положително число.")]
        public decimal? PriceEurPerKwh { get; set; }

        [Display(Name = "Снимки на станцията")]
        public List<IFormFile>? Photos { get; set; }
    }
}
