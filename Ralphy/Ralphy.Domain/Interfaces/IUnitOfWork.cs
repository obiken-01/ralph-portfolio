using Ralphy.Domain.Interfaces.Repositories;

namespace Ralphy.Domain.Interfaces
{
    public interface IUnitOfWork : IDisposable
    {
        IUserRepository Users { get; }
        IPostRepository Posts { get; }
        IPhotoRepository Photos { get; }
        ICommentRepository Comments { get; }
        ILocationRepository Locations { get; }

        IRefreshTokenRepository RefreshTokens { get; }

        ITagRepository Tags { get; }
        IPostTagRepository PostTags { get; }

        IAboutProfileRepository AboutProfiles { get; }
        IWorkExperienceRepository WorkExperiences { get; }
        ISkillRepository Skills { get; }
        IContactMessageRepository ContactMessages { get; }

        // Work repositories (v1.3 as Timekeeping, renamed in the Work module rollout)

        Task<int> SaveChangesAsync();
    }
}