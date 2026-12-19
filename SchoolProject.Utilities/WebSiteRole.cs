using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SchoolProject.Utilities
{
    public class WebSiteRole
    {
        public const string Website_Admin = "Admin";
        public const string Website_Teacher = "Teacher";
        public const string Website_Student = "Student";
        public static bool IsSupported(string role) =>
            role is Website_Admin or Website_Teacher or Website_Student;

        // Only these three roles may authenticate. A legacy role never gains Admin access.
        public static bool HasSupportedRoles(IEnumerable<string> roles) =>
            roles.Any() && roles.All(IsSupported);

    }
}
