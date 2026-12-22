using ExamSlot.Admin.Models;

namespace ExamSlot.Admin.Data;

public sealed partial class AdminStore
{
    public IReadOnlyList<SlotClashPair> DetectAllSlotClashes()
    {
        var clashes = new List<SlotClashPair>();
        for (int i = 0; i < ExamSlots.Count; i++)
        {
            for (int j = i + 1; j < ExamSlots.Count; j++)
            {
                var a = ExamSlots[i];
                var b = ExamSlots[j];
                if (a.ExamDate != b.ExamDate) continue;

                // Same interval overlap rule as scheduleUtils.js: Start1 < End2 && Start2 < End1
                bool timeOverlaps = a.StartTime < b.EndTime && b.StartTime < a.EndTime;
                if (!timeOverlaps) continue;

                if (string.Equals(a.Hall, b.Hall, StringComparison.OrdinalIgnoreCase))
                {
                    clashes.Add(new SlotClashPair(a, b, $"Same hall ({a.Hall}) & overlapping time"));
                }
                else if (string.Equals(a.BranchName, b.BranchName, StringComparison.OrdinalIgnoreCase))
                {
                    clashes.Add(new SlotClashPair(a, b, $"Same branch ({a.BranchName}) & overlapping time"));
                }
            }
        }
        return clashes;
    }
}
