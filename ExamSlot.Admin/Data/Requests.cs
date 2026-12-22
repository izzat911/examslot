using System.Net.Http.Json;
using ExamSlot.Admin.Models;

namespace ExamSlot.Admin.Data;

public sealed partial class AdminStore
{
    public IReadOnlyList<ChangeRequestItem> GetAllRequestsOrdered() =>
        PendingRequestQueue.Concat(ProcessedRequests.OrderByDescending(x => x.QueueNumber)).ToList();

    public ChangeRequestItem? PeekNextPendingRequest() =>
        PendingRequestQueue.TryPeek(out var item) ? item : null;

    public async Task<(bool Ok, string Message)> ProcessChangeRequestAsync(
        string id, ChangeRequestStatus decision, string remarks)
    {
        if (decision is not (ChangeRequestStatus.Approved or ChangeRequestStatus.Rejected))
            return (false, "Choose Approve or Reject.");
        if (remarks.Trim().Length < 3)
            return (false, "Enter remarks of at least three characters.");
        if (PeekNextPendingRequest()?.Id != id)
            return (false, "Process the oldest pending request first.");

        // The server rechecks the FIFO head under a database lock.
        var result = await SendAsync(() => client.PostAsJsonAsync("/api/admin/queue/" + id,
            new { status = decision.ToString(), remarks = remarks.Trim() }));
        return result.Ok ? (true, $"Request #{id} {decision.ToString().ToLowerInvariant()}.") : result;
    }
}
