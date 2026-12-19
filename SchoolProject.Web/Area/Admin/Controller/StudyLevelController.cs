var changes = batch.Rows.Where(r => r.Result is "up" or "down").ToDictionary(r => r.StudentId);
if (changes.Count > 0)
{
    foreach (var group in changes.Values.GroupBy(r => new { r.CurrentLevel, Proposed = r.ProposedLevel!.Value }))
    {
        var ids = group.Select(r => r.StudentId).ToArray();
        // Limit IN-list size and update only YearLevel.
        foreach (var chunk in ids.Chunk(500))
        {
            var level = group.Key.Proposed;
            var oldLevel = group.Key.CurrentLevel;
            var count = await db.Students.Where(s => chunk.Contains(s.Id) && !s.IsDeleted &&
                s.YearLevel == oldLevel &&
                (s.Status == StudentStatus.Studying || (int)s.Status == 0))
                .ExecuteUpdateAsync(set => set.SetProperty(s => s.YearLevel, level), ct);
            if (count != chunk.Length) throw new InvalidOperationException("Danh sách sinh viên đã thay đổi.");
        }
    }
}
var review = batch.Rows.Count(r => r.Result == "review");
var session = await db.YearlySessions.SingleAsync(s => s.Id == sessionId, ct);
// Leave unfinished batches open for correction. Rechecking is safe and does not increment levels twice.
if (review == 0 && !session.IsPromoted)
{
    session.IsPromoted = true;
    session.PromotedAt = DateTime.UtcNow;
}
else if (review > 0 && session.IsPromoted)
{
    session.IsPromoted = false;
    session.PromotedAt = null;
}
if (changes.Count > 0 || session.IsPromoted != batch.Session.IsPromoted)
    db.AuditLogs.Add(new AuditLog
    {
        UserId = actor,
        CreatedAt = DateTime.UtcNow,
        Action = $"StudyLevel:Session={sessionId};Up={changes.Values.Count(r => r.Result == "up")};Down={changes.Values.Count(r => r.Result == "down")};Review={review};Total={batch.Rows.Count}"
    });
await db.SaveChangesAsync(ct);
await tx.CommitAsync(ct);
return Ok(new
{
    updated = changes.Count,
    review,
    session.IsPromoted,
    session.PromotedAt,
    message = $"Đã cập nhật {changes.Count} sinh viên; {review} trường hợp cần kiểm tra."
});
        }
        catch (KeyNotFoundException e) { return NotFound(new { message = e.Message }); }
        catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); }
    }
}