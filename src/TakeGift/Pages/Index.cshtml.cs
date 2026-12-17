using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using TakeGift.Data;
using TakeGift.Models;
using TakeGift.Services;

namespace TakeGift.Pages;

/// <summary>TG-04: create a list and hand the owner their manage link.</summary>
public class IndexModel(AppDbContext db) : PageModel
{
    [BindProperty]
    public CreateListInput Input { get; set; } = new();

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostCreateAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var (publicToken, manageToken) = TokenGenerator.CreatePair();
        var list = new GiftList
        {
            PublicToken = publicToken,
            ManageToken = manageToken,
            Title = Input.Title.Trim(),
            OwnerName = Input.OwnerName.Trim(),
            Occasion = string.IsNullOrWhiteSpace(Input.Occasion) ? null : Input.Occasion.Trim(),
            OccasionDate = Input.OccasionDate,
            Note = string.IsNullOrWhiteSpace(Input.Note) ? null : Input.Note.Trim()
        };

        db.GiftLists.Add(list);
        await db.SaveChangesAsync();

        return Redirect($"/m/{manageToken}?created=true");
    }

    public class CreateListInput
    {
        [Required(ErrorMessage = "Give the list a title.")]
        [StringLength(120)]
        [Display(Name = "List title")]
        public string Title { get; set; } = string.Empty;

        [Required(ErrorMessage = "Tell your friends whose list this is.")]
        [StringLength(80)]
        [Display(Name = "Your name")]
        public string OwnerName { get; set; } = string.Empty;

        [StringLength(80)]
        public string? Occasion { get; set; }

        [DataType(DataType.Date)]
        [Display(Name = "Date")]
        public DateOnly? OccasionDate { get; set; }

        [StringLength(500)]
        public string? Note { get; set; }
    }
}
