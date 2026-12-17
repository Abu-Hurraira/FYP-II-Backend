using FolderManagementSystemAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FolderManagementSystemAPI.Controllers
{
    /// <summary>
    /// Imports read in the browser (graders, section students) parse Excel there. A Word file is
    /// first sent here and comes back as an .xlsx holding the document's table.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class ImportFilesController : ControllerBase
    {
        private const long MaxBytes = 20 * 1024 * 1024;

        // POST: api/ImportFiles/to-excel
        [HttpPost("to-excel")]
        [Consumes("multipart/form-data")]
        public IActionResult ConvertToExcel([FromForm] IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest(new { message = "A file is required." });
            if (file.Length > MaxBytes)
                return BadRequest(new { message = "The file is larger than 20 MB." });
            if (!ImportWorkbook.IsSupported(file.FileName))
                return BadRequest(new { message = ImportWorkbook.UnsupportedMessage });

            try
            {
                using var stream = file.OpenReadStream();
                using var workbook = ImportWorkbook.Open(stream, file.FileName);
                using var output = new MemoryStream();
                workbook.SaveAs(output);
                var name = Path.GetFileNameWithoutExtension(file.FileName) + ".xlsx";
                return File(output.ToArray(),
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", name);
            }
            catch (Exception)
            {
                return BadRequest(new { message = "The file could not be read. Save it again as .docx or .xlsx and retry." });
            }
        }
    }
}
