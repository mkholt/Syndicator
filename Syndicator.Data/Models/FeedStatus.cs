using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Syndicator.Data.Models
{
    public class FeedStatus : FeedBase
    {
        public int ItemCount { get; set; }
        public int Starred { get; set; }
        public int Unread { get; set; }
        public bool HasIcon { get; set; }
        public bool? SyncStatus { get; set; }
        public DateTimeOffset? SyncTime { get; set; }
        public string? SyncError { get; set; }
        public int? SyncItemCount { get; set; }
        public string? Tags { get; set; }
    }
}
