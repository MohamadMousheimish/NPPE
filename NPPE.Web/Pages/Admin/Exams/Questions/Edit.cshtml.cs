using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using NPPE.Application.Commands.Questions.UpdateQuestion;
using NPPE.Application.DTOs.Questions;
using NPPE.Application.Queries.Questions.GetQuestionById;
using NPPE.Web.Resources;
using System.ComponentModel.DataAnnotations;

namespace NPPE.Web.Pages.Admin.Exams.Questions
{
    [Authorize(Roles = "Admin")]
    public class EditModel : PageModel
    {
        private readonly IMediator _mediator;
        private readonly IStringLocalizer<SharedResource> _localizer;

        public EditModel(IMediator mediator, IStringLocalizer<SharedResource> localizer)
        {
            _mediator = mediator;
            _localizer = localizer;
        }

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public async Task<IActionResult> OnGetAsync(Guid id)
        {
            var question = await _mediator.Send(new GetQuestionByIdQuery(id));
            if (question == null)
                return NotFound();

            Input = new InputModel
            {
                Id = question.Id,
                ExamId = question.ExamId,
                Text = question.Text,
                ExplanationForCorrect = question.ExplanationForCorrect,
                ExplanationForIncorrect = question.ExplanationForIncorrect,
                // Same order (and letters) the admin details page and students see.
                Options = question.Options
                    .Select(o => new OptionInput { Id = o.Id, Text = o.Text, IsCorrect = o.IsCorrect })
                    .Take(4)
                    .ToList()
            };

            // Pad to 4 if missing (shouldn't happen, but safe)
            while (Input.Options.Count < 4)
                Input.Options.Add(new OptionInput());

            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid)
                return await OnGetAsync(Input.Id);

            if (Input.Options.Count(o => o.IsCorrect) != 1)
            {
                ModelState.AddModelError(string.Empty, _localizer["Please select exactly one correct answer."]);
                return Page();
            }

            await _mediator.Send(new UpdateQuestionCommand
            (
                Input.Id,
                Input.Text,
                Input.ExplanationForCorrect,
                Input.ExplanationForIncorrect,
                Input.Options.Select(o => new AnswerOptionDto
                (
                    o.Id,
                    o.Text, ' ',
                    o.IsCorrect
                )).ToList()
            ));

            TempData["SuccessMessage"] = "Question updated successfully.";
            return RedirectToPage("/Admin/Exams/Details", new { id = Input.ExamId });
        }

        public class InputModel
        {
            public Guid Id { get; set; }
            public Guid ExamId { get; set; }

            [Required(ErrorMessage = "Question text is required.")]
            [StringLength(2000, ErrorMessage = "Question text is too long.")]
            public string Text { get; set; } = string.Empty;
            [Required(ErrorMessage = "Feedback for correct answer is required.")]
            public string ExplanationForCorrect { get; set; } = string.Empty;
            [Required(ErrorMessage = "Feedback for incorrect answer is required.")]
            public string ExplanationForIncorrect { get; set; } = string.Empty;
            public List<OptionInput> Options { get; set; } = new();
        }

        public class OptionInput
        {
            public Guid? Id { get; set; }
            public string Text { get; set; } = string.Empty;
            public bool IsCorrect { get; set; }
        }
    }
}
