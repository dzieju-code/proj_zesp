using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace projekt_zespolowy.Models
{
    public class Tag
    {
        public int Id { get; set; }

        [Required]
        [Display(Name = "Nazwa tagu")]
        public string Name { get; set; }

        // POPRAWKA: Zainicjuj listę, aby walidator nie krzyczał o null
        public virtual ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();
    }
}