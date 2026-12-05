using OpenAHU.Contracts.Dtos;
namespace OpenAHU.Desktop.Features.Services;

public interface IGradeSummarySource
{
    bool IsDemoSummary => false;
    Task<GradeSummaryDto?> GetGradeSummaryAsync(string termId,CancellationToken ct);
}
