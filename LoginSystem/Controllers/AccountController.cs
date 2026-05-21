using Microsoft.AspNetCore.Mvc;
using LoginSystem.Data;
using LoginSystem.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;
using MailKit.Net.Smtp;
using MimeKit;

namespace LoginSystem.Controllers
{
    public class AccountController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly PasswordHasher<User> _passwordHasher;
        private readonly IConfiguration _configuration;

        public AccountController(ApplicationDbContext context, IConfiguration configuration)
        {
            _context = context;
            _passwordHasher = new PasswordHasher<User>();
            _configuration = configuration;

            if (!_context.Users.Any(x => x.Email == "admin@gmail.com"))
            {
                var admin = new User
                {
                    Name = "Administrator",
                    Email = "admin@gmail.com",
                    Role = "Admin"
                };

                admin.Password = _passwordHasher.HashPassword(admin, "Admin@123");

                _context.Users.Add(admin);
                _context.SaveChanges();
            }
        }

        private void SendOtpEmail(string email, string otp)
        {
            var senderName = _configuration["EmailSettings:SenderName"] ?? "";
            var senderEmail = _configuration["EmailSettings:SenderEmail"] ?? "";
            var smtpServer = _configuration["EmailSettings:SmtpServer"] ?? "";
            var username = _configuration["EmailSettings:Username"] ?? "";
            var password = _configuration["EmailSettings:Password"] ?? "";
            var port = int.Parse(_configuration["EmailSettings:Port"] ?? "587");

            var message = new MimeMessage();

            message.From.Add(new MailboxAddress(senderName, senderEmail));
            message.To.Add(MailboxAddress.Parse(email));

            message.Subject = "Your OTP Verification Code";

            message.Body = new TextPart("plain")
            {
                Text = $"Your OTP code is: {otp}\n\nThis OTP will expire in 5 minutes."
            };

            using (var client = new SmtpClient())
            {
                client.Connect(smtpServer, port, MailKit.Security.SecureSocketOptions.StartTls);
                client.Authenticate(username, password);
                client.Send(message);
                client.Disconnect(true);
            }
        }

        // REGISTER
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        public IActionResult Register(User user)
        {
            if (!ModelState.IsValid)
                return View(user);

            var existingUser = _context.Users.FirstOrDefault(x => x.Email == user.Email);

            if (existingUser != null)
            {
                ViewBag.Message = "Email already exists";
                return View(user);
            }

            user.Password = _passwordHasher.HashPassword(user, user.Password);
            user.Role = "User";

            _context.Users.Add(user);
            _context.SaveChanges();

            return RedirectToAction("Login");
        }

        // LOGIN
        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        public IActionResult Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var existingUser = _context.Users.FirstOrDefault(x => x.Email == model.Email);

            if (existingUser != null)
            {
                var result = _passwordHasher.VerifyHashedPassword(
                    existingUser,
                    existingUser.Password,
                    model.Password);

                if (result == PasswordVerificationResult.Success)
                {
                    var otp = new Random().Next(100000, 999999).ToString();

                    existingUser.OtpCode = otp;
                    existingUser.OtpExpiry = DateTime.Now.AddMinutes(5);

                    _context.SaveChanges();

                    SendOtpEmail(existingUser.Email, otp);

                    return RedirectToAction("VerifyOtp", new { email = existingUser.Email });
                }
            }

            ViewBag.Message = "Invalid email or password";
            return View(model);
        }

        // VERIFY OTP
        public IActionResult VerifyOtp(string email)
        {
            return View(new VerifyOtpViewModel
            {
                Email = email
            });
        }

        [HttpPost]
        public async Task<IActionResult> VerifyOtp(VerifyOtpViewModel model)
        {
            var user = _context.Users.FirstOrDefault(x => x.Email == model.Email);

            if (user == null)
            {
                ViewBag.Message = "User not found";
                return View(model);
            }

            if (user.OtpCode != model.OtpCode || user.OtpExpiry < DateTime.Now)
            {
                ViewBag.Message = "Invalid or expired OTP";
                return View(model);
            }

            user.OtpCode = null;
            user.OtpExpiry = null;

            _context.SaveChanges();

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.Name, user.Name),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, user.Role)
            };

            var identity = new ClaimsIdentity(
                claims,
                CookieAuthenticationDefaults.AuthenticationScheme);

            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal);

            if (user.Role == "Admin")
                return RedirectToAction("AdminDashboard");

            return RedirectToAction("Dashboard");
        }

        // USER DASHBOARD
        public IActionResult Dashboard()
        {
            if (!(User.Identity?.IsAuthenticated ?? false))
                return RedirectToAction("Login");

            ViewBag.UserName = User.Identity?.Name;
            ViewBag.UserEmail = User.FindFirst(ClaimTypes.Email)?.Value;

            return View();
        }

        // PROFILE
        public IActionResult Profile()
        {
            if (!(User.Identity?.IsAuthenticated ?? false))
                return RedirectToAction("Login");

            var email = User.FindFirst(ClaimTypes.Email)?.Value;

            var user = _context.Users.FirstOrDefault(x => x.Email == email);

            if (user == null)
                return RedirectToAction("Login");

            return View(user);
        }

        [HttpPost]
        public IActionResult Profile(User model)
        {
            if (!(User.Identity?.IsAuthenticated ?? false))
                return RedirectToAction("Login");

            var email = User.FindFirst(ClaimTypes.Email)?.Value;

            var user = _context.Users.FirstOrDefault(x => x.Email == email);

            if (user == null)
                return RedirectToAction("Login");

            user.Name = model.Name;
            user.Email = model.Email;

            _context.SaveChanges();

            ViewBag.Message = "Profile updated successfully";

            return View(user);
        }
        // CHANGE PASSWORD
        public IActionResult ChangePassword()
        {
            if (!(User.Identity?.IsAuthenticated ?? false))
                return RedirectToAction("Login");

            return View();
        }

        [HttpPost]
        public IActionResult ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var email = User.FindFirst(ClaimTypes.Email)?.Value;

            var user = _context.Users.FirstOrDefault(x => x.Email == email);

            if (user == null)
                return RedirectToAction("Login");

            var result = _passwordHasher.VerifyHashedPassword(
                user,
                user.Password,
                model.CurrentPassword);

            if (result != PasswordVerificationResult.Success)
            {
                ViewBag.Message = "Current password is incorrect";
                return View(model);
            }

            user.Password = _passwordHasher.HashPassword(user, model.NewPassword);

            _context.SaveChanges();

            ViewBag.Success = "Password changed successfully";

            return View();
        }

        // FORGOT PASSWORD
        public IActionResult ForgotPassword()
        {
            return View();
        }

        [HttpPost]
        public IActionResult ForgotPassword(ForgotPasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = _context.Users.FirstOrDefault(x => x.Email == model.Email);

            if (user == null)
            {
                ViewBag.Message = "Email not found";
                return View();
            }

            user.ResetToken = Guid.NewGuid().ToString();

            _context.SaveChanges();

            return RedirectToAction("ResetPassword", new { token = user.ResetToken });
        }

        // RESET PASSWORD
        public IActionResult ResetPassword(string token)
        {
            var user = _context.Users.FirstOrDefault(x => x.ResetToken == token);

            if (user == null)
                return RedirectToAction("Login");

            return View(new ResetPasswordViewModel
            {
                Token = token
            });
        }

        [HttpPost]
        public IActionResult ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = _context.Users.FirstOrDefault(x => x.ResetToken == model.Token);

            if (user == null)
                return RedirectToAction("Login");

            user.Password = _passwordHasher.HashPassword(user, model.NewPassword);
            user.ResetToken = null;

            _context.SaveChanges();

            return RedirectToAction("Login");
        }

        // ADMIN DASHBOARD
        public IActionResult AdminDashboard()
        {
            if (!(User.Identity?.IsAuthenticated ?? false))
                return RedirectToAction("Login");

            var adminEmail = User.FindFirst(ClaimTypes.Email)?.Value;
            var adminUser = _context.Users.FirstOrDefault(x => x.Email == adminEmail);

            if (adminUser == null || adminUser.Role != "Admin")
                return RedirectToAction("Login");

            var users = _context.Users.ToList();

            return View(users);
        }

        // DELETE USER
        public IActionResult DeleteUser(int id)
        {
            if (!(User.Identity?.IsAuthenticated ?? false))
                return RedirectToAction("Login");

            var adminEmail = User.FindFirst(ClaimTypes.Email)?.Value;
            var adminUser = _context.Users.FirstOrDefault(x => x.Email == adminEmail);

            if (adminUser == null || adminUser.Role != "Admin")
                return RedirectToAction("Login");

            var user = _context.Users.FirstOrDefault(x => x.Id == id);

            if (user != null && user.Role != "Admin")
            {
                _context.Users.Remove(user);
                _context.SaveChanges();
            }

            return RedirectToAction("AdminDashboard");
        }

        // LOGOUT
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(
                CookieAuthenticationDefaults.AuthenticationScheme);

            return RedirectToAction("Login");
        }
    }
}