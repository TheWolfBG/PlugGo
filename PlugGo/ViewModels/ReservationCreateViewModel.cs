using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace PlugGo.ViewModels
{
    public class ReservationCreateViewModel
    {
        public int? ReservationId { get; set; }

        [Required]
        public int StationId { get; set; }

        public string? StationName { get; set; }
        public string? StationAddress { get; set; }
        public string? StationDescription { get; set; }
        public string? OpeningHours { get; set; }
        public string? ConnectorTypesCsv { get; set; }
        public decimal? PriceEurPerKwh { get; set; }

        [Required]
        [DataType(DataType.Date)]
        public DateTime SelectedDate { get; set; } = DateTime.Today;

        [Required(ErrorMessage = "Избери начален час.")]
        public string StartHour { get; set; } = string.Empty;

        [Required(ErrorMessage = "Избери краен час.")]
        public string EndHour { get; set; } = string.Empty;

        public bool IsEditMode { get; set; }

        public bool IsOpenOnSelectedDate { get; set; }
        public string? WorkingStart { get; set; }
        public string? WorkingEnd { get; set; }
        public string? AvailabilityMessage { get; set; }

        public List<string> OccupiedSlots { get; set; } = new();
        public List<string> AvailableSlots { get; set; } = new();
    }
}