using Anamnez.Web.Domain.Entities;
using Anamnez.Web.DTOs;

namespace Anamnez.Web.Services.Interfaces;

public interface IPetService
{
    Task<IReadOnlyList<PetSummaryDto>> GetPetsForOwnerAsync(string ownerId, CancellationToken cancellationToken = default);

    Task<(ResourceAccessStatus Status, PetDetailDto? Pet)> GetPetDetailAsync(
        int petId,
        string callerUserId,
        bool isAdmin,
        bool isVeterinarian,
        CancellationToken cancellationToken = default);

    Task<(ResourceAccessStatus Status, PetVaccinationScheduleDto? Schedule)> GetVaccinationScheduleByIdAsync(
        int petId,
        string callerUserId,
        bool isAdmin,
        bool isVeterinarian,
        bool upcomingOnly = false,
        CancellationToken cancellationToken = default);

    Task<PetVaccinationScheduleDto?> GetVaccinationScheduleByNameForOwnerAsync(
        string ownerId,
        string petName,
        CancellationToken cancellationToken = default);

    Task<(Pet? Match, IReadOnlyList<PetSummaryDto> AmbiguousMatches)> ResolveOwnerPetAsync(
        string ownerId,
        string petName,
        int? petId = null,
        CancellationToken cancellationToken = default);

    Task<(ResourceAccessStatus Status, Pet? Entity)> GetEditablePetAsync(
        int petId,
        string callerUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<Pet> CreatePetAsync(Pet model, string ownerId, CancellationToken cancellationToken = default);

    Task<ResourceAccessStatus> UpdatePetAsync(int petId, Pet input, string callerUserId, bool isAdmin, CancellationToken cancellationToken = default);

    Task<(ResourceAccessStatus Status, string? ErrorMessage)> DeletePetAsync(
        int petId,
        string callerUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default);
}
