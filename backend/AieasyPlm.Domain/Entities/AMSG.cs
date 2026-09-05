using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("amsg")]
public class AMSG
{
    [Key]
    [Column("Id")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("MsgType")]
    [MaxLength(50)]
    public string? MsgType { get; set; }

    [Column("MsgFrom")]
    [MaxLength(50)]
    public string? MsgFrom { get; set; }

    [Column("MsgToRange")]
    [MaxLength(255)]
    public string? MsgToRange { get; set; }

    [Column("MsgTitle")]
    [MaxLength(50)]
    public string? MsgTitle { get; set; }

    [Column("Msg")]
    public string? Msg { get; set; }

    [Column("MsgLevel")]
    [MaxLength(255)]
    public string? MsgLevel { get; set; }

    [Column("IsSend")]
    public bool? IsSend { get; set; }

    [Column("SendDate")]
    public DateTime? SendDate { get; set; }

    [Column("IsRead")]
    public bool? IsRead { get; set; }

    [Column("ReadDate")]
    public DateTime? ReadDate { get; set; }
}
