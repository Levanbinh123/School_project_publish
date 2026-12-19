using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SchoolProject.Models
{
    public class AuditLog
    {
        public int Id { get; set; }

        public string UserId { get; set; }

        public string Action { get; set; }
        // Structured financial audit target; nullable for legacy/non-financial logs.
        public int? FeeId { get; set; }
        public string? FeeOperation { get; set; }
        public int? PaymentId { get; set; }
        // Snapshot identity at the time of confirmation, even if the account is renamed.
        public string? ActorName { get; set; }
        public string? ActorUserName { get; set; }

        public DateTime CreatedAt { get; set; }
        public ApplicationUser User {  get; set; }
    }
}
