using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResidentPortal.Data;
using ResidentPortal.Models;
using ResidentPortal.Security;
using ResidentPortal.Services;

namespace ResidentPortal.Controllers;

/// <summary>Resident "My Bills": a resident only ever sees and prints their own bills.</summary>
[Authorize(Policy = AuthPolicies.ResidentOnly)]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class BillManagementController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly MaintenanceBillService _bills;

    public BillManagementController(ApplicationDbContext db, MaintenanceBillService bills)
    {
        _db = db;
        _bills = bills;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var residentId = User.GetUserId();
        if (residentId is null)
            return Forbid();

        var items = await _db.MaintenanceBills
            .AsNoTracking()
            .Where(b => b.ResidentId == residentId.Value)
            .OrderByDescending(b => b.BillMonth)
            .ThenBy(b => b.BillName)
            .Select(b => new MyBillItem
            {
                Id = b.Id,
                BillMonth = b.BillMonth,
                DueDate = b.DueDate,
                TotalWithinDue = b.TotalWithinDue,
                TotalAfterDue = b.TotalAfterDue,
                Status = b.Status,
                PaidAt = b.PaidAt
            })
            .ToListAsync(cancellationToken);

        return View(items);
    }

    [HttpGet]
    public async Task<IActionResult> CompositeBills(CancellationToken cancellationToken)
    {
        var residentId = User.GetUserId();
        if (residentId is null)
            return Forbid();

        var months = await _db.MaintenanceBills.AsNoTracking()
            .Where(b => b.ResidentId == residentId.Value)
            .GroupBy(b => b.BillMonth)
            .Select(g => new ResidentCompositeMonthRow
            {
                BillMonth = g.Key,
                BillCount = g.Count(),
                TotalWithinDue = g.Sum(b => b.TotalWithinDue),
                TotalAfterDue = g.Sum(b => b.TotalAfterDue),
                UnpaidCount = g.Count(b => b.Status == BillStatuses.Unpaid)
            })
            .OrderByDescending(m => m.BillMonth)
            .ToListAsync(cancellationToken);

        ViewData["Title"] = "Composite Bills";
        return View(new ResidentCompositeBillsViewModel { Months = months });
    }

    [HttpGet]
    public async Task<IActionResult> PrintComposite(string month, CancellationToken cancellationToken)
    {
        var residentId = User.GetUserId();
        if (residentId is null)
            return Forbid();

        if (!MaintenanceBillCalculator.TryParseMonth(month, out var billMonth))
            return NotFound();

        var backUrl = Url.Action(nameof(CompositeBills), "BillManagement") ?? "/";
        var page = await _bills.BuildCompositePrintPageAsync(billMonth, [residentId.Value], backUrl, cancellationToken);
        if (page.Bills.Count == 0)
            return NotFound();

        return View("~/Views/Shared/CompositeBillPrint.cshtml", page);
    }

    [HttpGet]
    public async Task<IActionResult> Print(int id, CancellationToken cancellationToken)
    {
        var residentId = User.GetUserId();
        if (residentId is null)
            return Forbid();

        // Ownership is enforced in the query: another resident's bill id returns 404, same as a missing bill.
        var model = await _bills.BuildPrintModelAsync(id, residentId.Value, cancellationToken);
        if (model is null)
            return NotFound();

        model.BackUrl = Url.Action(nameof(Index), "BillManagement") ?? "/";
        return View(model);
    }
}
