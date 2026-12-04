using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace SmartVenue.Business.DTOs.Reviews
{
    public int Id { get; set; }

    [Required]
    public int ReviewId { get; set; }

    public int ReporterId { get; set; }

    [Required, StringLength(200)]
    public string Reason { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Details { get; set; }

    public ReportStatus Status { get; set; }
    public int? ResolvedByUserId { get; set; }
    public string? ResolutionNote { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
}
}
