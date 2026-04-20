using System;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace desktopKrasniyYakor.Models
{
    [Table("defect_records")]
    public class DefectRecord : BaseModel
    {
        [PrimaryKey("id")]
        public Guid Id { get; set; }

        [Column("created_at")]
        public DateTime CreatedAt { get; set; }

        [Column("batch_number")]
        public string BatchNumber { get; set; }

        [Column("shift")]
        public string Shift { get; set; }

        [Column("user_id")]
        public Guid UserId { get; set; }

        [Column("notes")]
        public string Notes { get; set; }
    }

    [Table("record_defects")]
    public class RecordDefect : BaseModel
    {
        [PrimaryKey("id")]
        public Guid Id { get; set; }

        [Column("record_id")]
        public Guid RecordId { get; set; }

        [Column("defect_id")]
        public int DefectId { get; set; }

        [Column("defect_count")]
        public int DefectCount { get; set; }

        [Column("created_at")]
        public DateTime CreatedAt { get; set; }
    }

    [Table("defects")]
    public class Defect : BaseModel
    {
        [PrimaryKey("id")]
        public int Id { get; set; }

        [Column("code")]
        public string Code { get; set; }

        [Column("name")]
        public string Name { get; set; }

        [Column("category")]
        public string Category { get; set; }

        [Column("sort_order")]
        public int SortOrder { get; set; }

        [Column("is_active")]
        public bool IsActive { get; set; }
    }
}