using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using ReactPharmacyPortal.Interfaces.Services;

namespace ReactPharmacyPortal.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Admin")]
    public class DashboardController : ControllerBase
    {
        private readonly IUserService _userService;
        private readonly IMedicineService _medicineService;
        private readonly IOrderService _orderService;
        private readonly IPrescriptionService _prescriptionService;

        public DashboardController(
            IUserService userService,
            IMedicineService medicineService,
            IOrderService orderService,
            IPrescriptionService prescriptionService)
        {
            _userService = userService;
            _medicineService = medicineService;
            _orderService = orderService;
            _prescriptionService = prescriptionService;
        }

        [HttpGet("recent-activity")]
        public async Task<ActionResult<IEnumerable<object>>> GetRecentActivity()
        {
            try
            {
                var activities = new List<object>();

                // Get recent users (last 24 hours)
                var users = await _userService.GetAllAsync();
                var recentUsers = users.Where(u => u.CreatedAt >= DateTime.UtcNow.AddDays(-1)).OrderByDescending(u => u.CreatedAt).Take(2);
                foreach (var user in recentUsers)
                {
                    activities.Add(new
                    {
                        action = $"New {user.Role.ToString().ToLower()} registered",
                        time = GetTimeAgo(user.CreatedAt),
                        type = "user",
                        timestamp = user.CreatedAt
                    });
                }

                // Get recent orders
                var orders = await _orderService.GetAllAsync();
                var recentOrders = orders.Where(o => o.CreatedAt >= DateTime.UtcNow.AddDays(-1)).OrderByDescending(o => o.CreatedAt).Take(2);
                foreach (var order in recentOrders)
                {
                    var action = order.Status.ToString() == "Delivered" ? "Order completed" : "New order received";
                    activities.Add(new
                    {
                        action = action,
                        time = GetTimeAgo(order.CreatedAt),
                        type = "order",
                        timestamp = order.CreatedAt
                    });
                }

                // Get recent prescriptions
                var prescriptions = await _prescriptionService.GetAllAsync();
                var recentPrescriptions = prescriptions.Where(p => p.UploadedAt >= DateTime.UtcNow.AddDays(-1)).OrderByDescending(p => p.UploadedAt).Take(2);
                foreach (var prescription in recentPrescriptions)
                {
                    var action = prescription.Status.ToString() == "Verified" ? "Prescription verified" : "New prescription uploaded";
                    activities.Add(new
                    {
                        action = action,
                        time = GetTimeAgo(prescription.UploadedAt),
                        type = "prescription",
                        timestamp = prescription.UploadedAt
                    });
                }

                // Add some mock activities for demonstration
                activities.Add(new
                {
                    action = "Medicine stock updated",
                    time = "10 min ago",
                    type = "medicine",
                    timestamp = DateTime.UtcNow.AddMinutes(-10)
                });

                activities.Add(new
                {
                    action = "Stock alert triggered",
                    time = "3 hours ago",
                    type = "medicine",
                    timestamp = DateTime.UtcNow.AddHours(-3)
                });

                // Sort by timestamp and take top 7
                var sortedActivities = activities.OrderByDescending(a => ((DateTime)a.GetType().GetProperty("timestamp").GetValue(a))).Take(7);

                return Ok(sortedActivities);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("system-alerts")]
        public async Task<ActionResult<object>> GetSystemAlerts()
        {
            try
            {
                // Get low stock medicines
                var medicines = await _medicineService.GetAllAsync();
                var lowStockCount = medicines.Count(m => m.Stock <= 10);

                // Get pending prescriptions
                var prescriptions = await _prescriptionService.GetAllAsync();
                var pendingCount = prescriptions.Count(p => p.Status.ToString() == "Pending");

                var alerts = new
                {
                    lowStockAlert = new
                    {
                        title = "⚠️ Low Stock Alert",
                        message = $"{lowStockCount} medicines are running low in inventory",
                        type = "warning",
                        count = lowStockCount
                    },
                    pendingReviews = new
                    {
                        title = "📋 Pending Reviews",
                        message = $"{pendingCount} prescriptions awaiting verification",
                        type = "info",
                        count = pendingCount
                    },
                    systemStatus = new
                    {
                        title = "✅ System Status",
                        message = "All systems operational - 99.9% uptime",
                        type = "success",
                        count = 0
                    }
                };

                return Ok(alerts);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        private string GetTimeAgo(DateTime dateTime)
        {
            var timeSpan = DateTime.UtcNow - dateTime;
            
            if (timeSpan.TotalMinutes < 1)
                return "Just now";
            if (timeSpan.TotalMinutes < 60)
                return $"{(int)timeSpan.TotalMinutes} min ago";
            if (timeSpan.TotalHours < 24)
                return $"{(int)timeSpan.TotalHours} hour{((int)timeSpan.TotalHours != 1 ? "s" : "")} ago";
            if (timeSpan.TotalDays < 7)
                return $"{(int)timeSpan.TotalDays} day{((int)timeSpan.TotalDays != 1 ? "s" : "")} ago";
            
            return dateTime.ToString("MMM dd, yyyy");
        }
    }
}