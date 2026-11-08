using AutoMapper;
using Scadex.Business.Abstract;
using Scadex.Core.Utils.ResultPattern;
using Scadex.Core.Utils.Validation;
using Scadex.DataAccess.UoW;
using Scadex.Model.Dtos.RolePermission.Queries;
using Scadex.Model.Entities;

namespace Scadex.Business.Concrete;

public class RolePermissionService : IRolePermissionService
{
    private const string PermissionIdsField = "PermissionIds";

    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidationService _validationService;
    private readonly IMapper _mapper;
    public RolePermissionService(IUnitOfWork unitOfWork, IValidationService validationService, IMapper mapper)
    {
        _unitOfWork = unitOfWork;
        _validationService = validationService;
        _mapper = mapper;
    }

    /// <inheritdoc />
    public async Task<Result<ICollection<RolePermissionDto>>> GetByRoleAsync(Guid roleId, CancellationToken cancellationToken = default)
    {
        var result = await _unitOfWork.RolePermissions.GetAllAsync<RolePermissionDto>(configurationProvider: _mapper.ConfigurationProvider, where: (f) => f.RoleId == roleId, cancellationToken: cancellationToken);
        return Result<ICollection<RolePermissionDto>>.Success(result ?? new List<RolePermissionDto>());
    }

    /// <inheritdoc />
    public async Task<Result> SyncRolePermissionsAsync(Guid roleId, ICollection<int> permissionIds, CancellationToken cancellationToken = default)
    {
        var roleExists = await _unitOfWork.Roles.GetAllAsync(select: r => r.Id, where: r => r.Id == roleId, cancellationToken: cancellationToken);
        if (roleExists == null || roleExists.Count == 0)
            return Result.NotFound(message: $"Rol bulunamadı: {roleId}");

        var wanted = (permissionIds ?? Array.Empty<int>()).Distinct().ToHashSet();

        // Gönderilen izinlerin hepsi katalogda var mı? Yanlış kimlik istemci hatasıdır (400), sunucu hatası değil.
        if (wanted.Count > 0)
        {
            var requested = wanted.ToList();
            var knownPermissions = await _unitOfWork.Permissions.GetAllAsync(select: p => p.Id, where: p => requested.Contains(p.Id), cancellationToken: cancellationToken) ?? new List<int>();
            var unknown = requested.Except(knownPermissions).ToArray();
            if (unknown.Length > 0)
            {
                var message = $"Tanımlı olmayan izin: {string.Join(", ", unknown)}";
                return Result.Validation(new Dictionary<string, string[]> { [PermissionIdsField] = new[] { message } }, message: message);
            }
        }

        try
        {
            await _unitOfWork.BeginTransactionAsync(cancellationToken);

            var existing = await _unitOfWork.RolePermissions.GetAllAsync(where: f => f.RoleId == roleId, cancellationToken: cancellationToken) ?? new List<RolePermission>();
            var existingIds = existing.Select(f => f.PermissionId).ToHashSet();

            var toAdd = wanted.Where(id => !existingIds.Contains(id)).Select(id => new RolePermission { RoleId = roleId, PermissionId = id }).ToList();
            var toRemove = existing.Where(f => !wanted.Contains(f.PermissionId)).ToList();

            if (toAdd.Count == 0 && toRemove.Count == 0)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result.Success();
            }

            if (toRemove.Count > 0)
                await _unitOfWork.RolePermissions.DeleteAndSaveAsync(toRemove, cancellationToken);
            if (toAdd.Count > 0)
                await _unitOfWork.RolePermissions.AddAndSaveAsync(toAdd, cancellationToken);

            await _unitOfWork.CommitTransactionAsync(cancellationToken);
            return Result.Success();
        }
        catch (Exception)
        {
            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
            throw;
        }
    }
}
