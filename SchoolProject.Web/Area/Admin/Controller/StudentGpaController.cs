using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SchoolProject.Servies;
using System.Security.Claims;

namespace SchoolProject.Web.Area.Admin.Controller
{
    [ApiController]
    [Route("api/student/gpa")]
    [Authorize(Roles = "Student")]
    public class StudentGpaController : ControllerBase
    {
        private readonly IGpaService _gpaService;

        public StudentGpaController(IGpaService gpaService)
        {
            _gpaService = gpaService;
        }

        private string GetUserId()
        {
            return User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? throw new UnauthorizedAccessException();
        }

        // GET: api/student/gpa/semester/{sessionId}
        [HttpGet("semester/{sessionId:int}")]
        public async Task<IActionResult> GetSemester(int sessionId)
        {
            try
            {
                var result = await _gpaService
                    .GetMySemesterResult(GetUserId(), sessionId);

                return Ok(result);
            }
            catch (UnauthorizedAccessException)
            {
                return Unauthorized();
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        // GET: api/student/gpa/transcript
        [HttpGet("transcript")]
        public async Task<IActionResult> GetTranscript()
        {
            try
            {
                var result = await _gpaService
                    .GetMyTranscript(GetUserId());

                return Ok(result);
            }
            catch (UnauthorizedAccessException)
            {
                return Unauthorized();
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }
    }
}