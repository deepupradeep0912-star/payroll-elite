using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Newtonsoft.Json;

namespace PayrollApp.API.Models
{
    [Table("payroll_d365_inputs")]
    public class PayrollInputD365
    {
        [Key]
        [Column("id")]
        public Guid Id { get; set; }

        [Column("employee_number")]
        public string EmployeeNumber { get; set; }

        [Column("pay_components")]
        public string PayComponentsJson { get; set; }

        [NotMapped]
        public dynamic PayComponents 
        { 
            get => string.IsNullOrEmpty(PayComponentsJson) ? null : JsonConvert.DeserializeObject(PayComponentsJson);
            set => PayComponentsJson = JsonConvert.SerializeObject(value);
        }

        [Column("working_hours")]
        public decimal? WorkingHours { get; set; }

        [Column("working_days")]
        public decimal? WorkingDays { get; set; }

        [Column("ot_hours")]
        public decimal? OvertimeHours { get; set; }

        [Column("loans")]
        public decimal? Loans { get; set; }

        [Column("adjustments")]
        public decimal? Adjustments { get; set; }

        [Column("period_month")]
        public int PeriodMonth { get; set; }

        [Column("period_year")]
        public int PeriodYear { get; set; }

        [Column("created_at")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [Column("user_id")]
        public Guid? UserId { get; set; }
    }
}
