// DUMMY (learning example): the smallest possible controller. No database, only made-up data.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FolderManagementSystemAPI.Controllers;

/// <summary>Class name "DummyController" minus "Controller" gives the URL: api/Dummy.</summary>
[Route("api/[controller]")]
[ApiController]
[AllowAnonymous] // Opens without login. Real controllers should NOT have this line.
public class DummyController : ControllerBase
{
    /// <summary>GET api/Dummy: returns one random letter, a random number and a small list as JSON.</summary>
    [HttpGet]
    public IActionResult GetDummyData()
    {
        var letter = (char)('A' + Random.Shared.Next(26));

        // Ok(...) sends status 200 and turns this object into JSON for the screen.
        return Ok(new
        {
            message = "Hello from DummyController!",
            letter = letter.ToString(),
            number = Random.Shared.Next(1, 101),
            students = new[]
            {
                new { id = 1, name = "Dummy Student 1" },
                new { id = 2, name = "Dummy Student 2" },
                new { id = 3, name = "Dummy Student 3" }
            }
        });
    }
}
