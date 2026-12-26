using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Data;
using Ralphy.Api.Entities;

namespace Ralphy.Api.Portfolio.Repositories
{
    public class AboutProfileRepository : IAboutProfileRepository
    {
        private readonly AppDbContext _context;

        public AboutProfileRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<AboutProfile?> GetAsync()
            => await _context.AboutProfiles.FirstOrDefaultAsync();

        public async Task<AboutProfile> CreateAsync(AboutProfile profile)
        {
            _context.AboutProfiles.Add(profile);
            await _context.SaveChangesAsync();
            return profile;
        }

        public async Task UpdateAsync(AboutProfile profile)
        {
            _context.AboutProfiles.Update(profile);
            await _context.SaveChangesAsync();
        }
    }
}