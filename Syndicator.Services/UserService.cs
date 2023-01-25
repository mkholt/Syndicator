using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Syndicator.Data;
using Syndicator.Data.Models;
using Syndicator.Services.Extensions;
using Syndicator.Services.Security;

namespace Syndicator.Services
{
    public class UserService
    {
        private readonly SyndicatorContext _dbContext;
        private readonly IHttpContextAccessor _httpContext;

        public UserService(SyndicatorContext dbContext, IHttpContextAccessor httpContext)
        {
            _dbContext = dbContext;
            _httpContext = httpContext;
        }

        public bool IsAdmin => _httpContext.HttpContext?.User?.IsInRole(AppRole.Administrators) ?? false;

        public string Username => _httpContext.HttpContext?.User?.Username() ?? throw new Exception("Cannot find username in HttpContext");

        private int? _userId;
        public async Task<int?> GetUserId(int? adminUserId = null)
        {
            if (IsAdmin) return adminUserId;
            if (_userId is not null) return _userId.Value;

            _userId = await _dbContext.Users.Where(u => u.Email == Username).Select(u => u.Id).FirstOrDefaultAsync();

            if (_userId == 0)
            {
                var user = new User
                {
                    Name = _httpContext.HttpContext?.User?.Name() ?? "John Doe",
                    Email = Username ?? throw new Exception("Cannot identify username")
                };

                _dbContext.Add(user);
                await _dbContext.SaveChangesAsync();

                _userId = user.Id;
            }

            return _userId.Value;
        }

        public IQueryable<TEntity> Owned<TEntity>(IQueryable<TEntity> entities) where TEntity : class, IUserOwned
            => IsAdmin ? entities : entities.Include(e => e.User).Where(e => e.User.Email == Username);
    }
}
