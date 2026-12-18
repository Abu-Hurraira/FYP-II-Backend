/* QUESTION-POOL (switched off): the endpoints. TO SWITCH ON: add one more / at the very start of this file, so it begins with //*

using FolderManagementSystemAPI.DTOs;
using FolderManagementSystemAPI.Services;
using Microsoft.AspNetCore.Mvc;

namespace FolderManagementSystemAPI.Controllers;

/// <summary>Endpoints under api/QuestionPool/offered-course/{id}. All rules are in QuestionPoolService.</summary>
[Route("api/[controller]/offered-course/{offeredCourseId:int}")]
[ApiController]
public class QuestionPoolController : ControllerBase
{
    private readonly QuestionPoolService _pool;

    public QuestionPoolController(QuestionPoolService pool)
    {
        _pool = pool;
    }

    private int Me => GraderAccessService.GetUserId(User) ?? 0;

    [HttpGet]
    public async Task<IActionResult> Get(int offeredCourseId, [FromQuery] string examType = "Mid")
    {
        try { return Ok(await _pool.GetAsync(offeredCourseId, examType, Me)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost]
    public async Task<IActionResult> Propose(int offeredCourseId, ProposeQuestionDto dto)
    {
        try
        {
            await _pool.ProposeAsync(offeredCourseId, dto, Me);
            return Ok(new { message = "Question sent to the paper setter." });
        }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPut("{proposalId:int}/accept")]
    public async Task<IActionResult> Accept(int offeredCourseId, int proposalId, AcceptQuestionDto dto)
    {
        try
        {
            await _pool.AcceptAsync(offeredCourseId, proposalId, dto, Me);
            return Ok(new { message = "Question added to the paper." });
        }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPut("{proposalId:int}/reject")]
    public async Task<IActionResult> Reject(int offeredCourseId, int proposalId, RejectQuestionDto dto)
    {
        try
        {
            await _pool.RejectAsync(offeredCourseId, proposalId, dto.Reason, Me);
            return Ok(new { message = "Question rejected." });
        }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }
}

//*/
