using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SchoolProject.Servies;

namespace SchoolProject.Web.Area.Admin.Controller
{
    [ApiController]
    [Route("api/admin/students/{studentId:int}/gpa")]
    [Authorize(Roles = "Admin")]
    public class AdminStudentGpaController : ControllerBase
    {
        private readonly IGpaService _gpaService;

        public AdminStudentGpaController(IGpaService gpaService)
        {
            _gpaService = gpaService;
        }

        // GET: api/admin/students/{studentId}/gpa/semester/{sessionId}
        [HttpGet("semester/{sessionId:int}")]
        public async Task<IActionResult> GetSemester(
            int studentId,
            int sessionId)
        {
            try
            {
                var result = await _gpaService
                    .GetSemesterResult(studentId, sessionId);

                return Ok(result);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        // GET: api/admin/students/{studentId}/gpa/transcript
        [HttpGet("transcript")]
        public async Task<IActionResult> GetTranscript(int studentId)
        {
            try
            {
                var result = await _gpaService.GetTranscript(studentId);

                return Ok(result);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }
    }
}