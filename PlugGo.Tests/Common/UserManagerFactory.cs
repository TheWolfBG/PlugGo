using System.Collections.Generic;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;

namespace PlugGo.Tests.Common
{
    public static class UserManagerFactory
    {
        public static UserManager<IdentityUser> Create()
        {
            var store = new Mock<IUserStore<IdentityUser>>();

            return new UserManager<IdentityUser>(
                store.Object,
                Options.Create(new IdentityOptions()),
                new PasswordHasher<IdentityUser>(),
                new List<IUserValidator<IdentityUser>>(),
                new List<IPasswordValidator<IdentityUser>>(),
                new UpperInvariantLookupNormalizer(),
                new IdentityErrorDescriber(),
                null,
                new Mock<ILogger<UserManager<IdentityUser>>>().Object);
        }
    }
}