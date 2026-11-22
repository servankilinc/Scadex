using AutoMapper;
using AutoMapper.QueryableExtensions;
using Microsoft.EntityFrameworkCore;
using Scadex.Core.Utils.Pagination;
using Scadex.DataAccess.Abstract;
using Scadex.DataAccess.Contexts;
using Scadex.DataAccess.Repository;
using Scadex.Model.Dtos.ChannelEvent.Queries;
using Scadex.Model.Entities;

namespace Scadex.DataAccess.Concrete;

public class ChannelEventRepository : RepositoryBase<ChannelEvent, AppDbContext>, IChannelEventRepository
{
    public ChannelEventRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<PaginationResponse<ChannelEventDto>> GetReport(IConfigurationProvider configurationProvider, ChannelEventQueryRequest request, CancellationToken cancellationToken = default)
    {
        var query = _context.ChannelEvents.AsNoTracking().Where(e => e.AutomationId == request.AutomationId);

        if (request.IoChannelId.HasValue)
            query = query.Where(e => e.IoChannelId == request.IoChannelId.Value);

        if (request.FromUtc.HasValue)
            query = query.Where(e => e.OccurredAtUtc >= request.FromUtc.Value);

        if (request.ToUtc.HasValue)
            query = query.Where(e => e.OccurredAtUtc <= request.ToUtc.Value);

        return await query
            .OrderByDescending(e => e.OccurredAtUtc)
            .ProjectTo<ChannelEventDto>(configurationProvider)
            .ToPaginateAsync(request.ToPaginationRequest(), cancellationToken);
    }
}
