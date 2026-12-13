using System;
using System.Collections.Generic;

namespace App02.Models;

public partial class Equipment
{
    public int Id { get; set; }

    public string InventoryNumber { get; set; } = null!;

    public string Name { get; set; } = null!;

    public int SubdivisionId { get; set; }

    public bool IsDeleted { get; set; }

    public virtual Subdivision Subdivision { get; set; } = null!;

    public virtual ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();
}
