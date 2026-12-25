using MailKit.Security;
using Microsoft.AspNetCore.Identity.Data;
using CloneGitHub.BLL.DTO;
using CloneGitHub.BLL.Interfaces;
using Microsoft.AspNetCore.Mvc;
using CloneGitHub.Models;
using MimeKit;
using MailKit.Net.Smtp;
using CloneGitHub.DAL.Entities;
using System.Security.Claims;

namespace CloneGitHub.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class UserController : Controller
    {

        private readonly IUserService _userService;
        private readonly JwtTokenGenerator _jwtTokenGenerator;
        private static readonly Dictionary<string, string> resetCodes = new();

        public UserController(IUserService userService, JwtTokenGenerator jwtTokenGenerator)
        {

            _userService = userService;
            _jwtTokenGenerator = jwtTokenGenerator;
        }


        [HttpGet]

        public async Task<ActionResult<IEnumerable<UserDTO>>> GetUsers()
        {
            return Ok(await _userService.GetAllUsers());
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<UserDTO>> GetUser(int id)
        {
            var user = await _userService.GetUser(id);

            if (user == null)
            {
                if (user == null)
                {
                    return NotFound();
                }

                return Ok(user);
            }
            return null;
        }

        [HttpPut]

        public async Task<ActionResult<UserDTO>> UpdateUser(UserDTO userDTO)
        {
            if (userDTO == null)
            {
                return BadRequest();
            }

            await _userService.UpdateUser(userDTO);
            return Ok(userDTO);
        }

        [HttpPost]
        public async Task<IActionResult> CreateUser(UserDTO userDTO)
        {

            if (userDTO == null)
            {
                Console.WriteLine($"Какое-то поле является пустым: {ModelState.IsValid}");
                return BadRequest();
            }

            // Проверка: уже существует пользователь с таким Email или UserName
            var existingUser = await _userService.GetUserByEmail(userDTO.Email)
                            ?? await _userService.GetUser(userDTO.UserName);


            if (existingUser != null)
            {
                return Conflict("Пользователь с таким email или логином уже существует.");
            }

            var salt = PasswordHasher.GenerateSalt();
            var hash = PasswordHasher.HashPassword(userDTO.Password, salt);

            userDTO.Salt = salt;
            userDTO.Password = hash;

            await _userService.CreateUser(userDTO);

            var createdUser = await _userService.GetUser(userDTO.UserName);

            // Генерируем JWT токен
            var token = _jwtTokenGenerator.GenerateToken(createdUser);
            SetAuthCookies(createdUser, token);

            return Ok(new { success = true, username = createdUser.UserName });
        }

        [HttpGet("username")]
        public async Task<ActionResult<bool>> isExistsUsername([FromQuery] string username) {
            if (string.IsNullOrWhiteSpace(username)) {
                return BadRequest("Username is empty");
            }
            var user = await _userService.GetUser(username);
            if (user != null)
            {
                return Ok(true);
            }
            return Ok(false);
        }
        [HttpGet("email")]
        public async Task<ActionResult<bool>> isExistsEmail([FromQuery] string email) {
            if (string.IsNullOrWhiteSpace(email))
            {
                return BadRequest("Username is empty");
            }
            var user = await _userService.GetUserByEmail(email);
            if (user != null)
            {
                return Ok(true);
            }
            return Ok(false);
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] Models.LoginRequest loginRequest)
        {

            Console.WriteLine($"Login request: {loginRequest.Username}, {loginRequest.Password}");


            if (loginRequest == null)
            {
                return Ok(new { success = false, message = "Invalid request" });
            }

            var user = await _userService.GetUser(loginRequest.Username)
                    ?? await _userService.GetUserByEmail(loginRequest.Username);


            if (user == null)
            {
                return Ok(new { success = false, message = $"Пользователь с таким логином или email не найден: {loginRequest.Username}" });
            }

            bool passwordValid = PasswordHasher.VerifyPassword(loginRequest.Password, user.Password, user.Salt);
            //bool passwordValid = user.Password == loginRequest.Password;

            if (!passwordValid)
            {
                return Ok(new { success = false, message = "Неверный логин или пароль." });
            }

                // Генерируем JWT токен
                var token = _jwtTokenGenerator.GenerateToken(user);
                SetAuthCookies(user, token);

            return Ok(new { success = true, username = user.UserName });
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> DeleteUser(int id)
        {

            var user = await _userService.GetUser(id);

            if (user == null)
            {
                if (user == null)
                {
                    return NotFound();
                }

                await _userService.DeleteUser(id);
                return Ok(user);
            }
            return null;
        }

        // Reset password
        [HttpPost("forgot-password")]

        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
        {
            var user = await _userService.GetUserByEmail(request.Email);
            if (user == null)
                return NotFound("Пользователь с таким email не найден.");

            var code = new Random().Next(100000, 999999).ToString();
            resetCodes[request.Email] = code;

            var bodyHtml = $@"
                <div style='max-width: 600px; margin: auto; border: 1px solid #e1e4e8; padding: 32px; font-family: Arial, sans-serif;'>
                    <div style='text-align: center; margin-bottom: 24px;'>
                        <img src='https://cdn-icons-png.flaticon.com/512/25/25231.png' alt='GitHub Logo' width='64' height='64' />
                    </div>
                    <h2 style='text-align: center; color: #333;'>GitHub password reset</h2>
                    <p style='font-size: 16px; color: #333;'>
                        We heard that you lost your GitHub password. Sorry about that!<br/>
                        But don't worry! You can use the following code to reset your password:
                    </p>
                    <div style='text-align: center; margin: 24px 0;'>
                        <a href='https://{HttpContext.Request.Host}/api/User/verify-reset-code?email={request.Email}&code={code}'
                           style='background-color: #2ea44f; color: white; padding: 12px 20px; border-radius: 6px;
                                  text-decoration: none; font-weight: bold; display: inline-block;'>
                            Reset your password
                        </a>
                    </div>
                    <p style='font-size: 14px; color: #6a737d;'>
                        You're receiving this email because a password reset was requested for your account.
                    </p>
                </div>";

            Console.WriteLine($"Отправка кода сброса на почту: {request.Email}\nКод: {code}");
            await SendEmailAsync(request.Email, "[BranchPoint] Please reset your password", bodyHtml);

            return Ok($"Код сброса отправлен на почту.");
        }
        [HttpGet("verify-reset-code")]

        public async Task<IActionResult> VerifyResetCode([FromQuery] string email, [FromQuery] string code)
        {
            var result = await VerifyCodeAsync(email, code);

            if (result)
            {
                Console.WriteLine($"Код сброса для {email} подтверждён.");
                return Redirect($"http://localhost:3000/login?email={email}&code={code}");
            }

            else
            {
                return BadRequest("Неверный код подтверждения.");
            }
        }
        [HttpPost("reset-password")]

        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordViewModel request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            if (!resetCodes.TryGetValue(request.Email, out var storedCode) || storedCode != request.Code)
                return BadRequest("Неверный код.");

            var user = await _userService.GetUserByEmail(request.Email);
            if (user == null)
                return NotFound("Пользователь с таким email не найден.");

            var salt = PasswordHasher.GenerateSalt();
            var hash = PasswordHasher.HashPassword(request.NewPassword, salt);

            user.Salt = salt;
            user.Password = hash;
            //user.Password = request.NewPassword;

            await _userService.UpdateUser(user);

            resetCodes.Remove(request.Email);

            return Ok("Пароль успешно обновлён.");
        }




        private async Task<bool> VerifyCodeAsync(string email, string code)
        {
            var user = await _userService.GetUserByEmail(email);

            if (user == null)
                return false;

            if (!resetCodes.TryGetValue(email, out var storedCode) || storedCode != code)
                return false;

            return true;
        }

        private async Task SendEmailAsync(string to, string subject, string body)
        {
            const string email = "BranchPoint00@gmail.com";
            const string password = "suei plvg nhuv mnjz";

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress("GitHub-Clone", email));
            message.To.Add(MailboxAddress.Parse(to));
            message.Subject = subject;
            message.Body = new TextPart("html") { Text = body };

            using var client = new SmtpClient();
            await client.ConnectAsync("smtp.gmail.com", 587, SecureSocketOptions.StartTls);
            await client.AuthenticateAsync(email, password);
            try
            {
                client.ServerCertificateValidationCallback = (s, c, h, e) => true;
                client.MessageSent += (sender, args) => Console.WriteLine("Message Sent: " + args.ResponseText);
                await client.SendAsync(new SmtpSendRequest(message));
                Console.WriteLine("Email sent!");
            }
            catch (Exception ex)
            {
                Console.WriteLine("Ошибка при отправке: " + ex.Message);
            }
            finally
            {
                await client.DisconnectAsync(true);
            }
        }


        private void SetAuthCookies(UserDTO userDTO, string token)
        {
            var isHttps = HttpContext.Request.IsHttps;

            var userCookieOptions = new CookieOptions
            {
                HttpOnly = false,
                Path = "/",
                Secure = isHttps,
                SameSite = isHttps ? SameSiteMode.None : SameSiteMode.Lax,
                Expires = DateTimeOffset.UtcNow.AddDays(7)
            };


            var tokenCookieOptions = new CookieOptions
            {
                HttpOnly = true,
                Path = "/",
                Secure = isHttps,
                SameSite = isHttps ? SameSiteMode.None : SameSiteMode.Lax,
                Expires = DateTimeOffset.UtcNow.AddDays(7)
            };

            Response.Cookies.Append("dotcom_user", userDTO.UserName, userCookieOptions);
            Response.Cookies.Append("user_session", token, tokenCookieOptions);
        }

        private void ClearAuthCookies()
        {
            var isHttps = HttpContext.Request.IsHttps;
            var cookieOptions = new CookieOptions
            {
                Path = "/",
                Secure = isHttps,
                SameSite = isHttps ? SameSiteMode.None : SameSiteMode.Lax
            };

            Response.Cookies.Delete("dotcom_user", cookieOptions);
            Response.Cookies.Delete("user_session", cookieOptions);
            Response.Cookies.Delete("dotcom_user");
            Response.Cookies.Delete("user_session");
        }

        [HttpPost("logout")]
        public IActionResult Logout()
        {
            ClearAuthCookies();
            return Ok(new { message = "Выход выполнен успешно" });
        }

        [HttpGet("search")]
        public async Task<IActionResult> SearchUsers([FromQuery] string query)
        {
            if (string.IsNullOrWhiteSpace(query))
                return BadRequest("Query is empty");

            var users = await _userService.GetAllUsers();
            var result = users
                .Where(u => u.UserName.Contains(query, StringComparison.OrdinalIgnoreCase))
                .Select(u => new {
                    u.UserName
                });

            return Ok(result);
        }
        
        [HttpGet("current")]
        public IActionResult Current()
        {
            var userName = Request.Cookies["dotcom_user"];
            var token = Request.Cookies["user_session"];

            if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(token))
            {
                ClearAuthCookies();
                return Ok(new { username = (string?)null });
            }

            var principal = _jwtTokenGenerator.ValidateToken(token);
            var tokenUserName = principal?.FindFirst(ClaimTypes.Name)?.Value;

            if (string.IsNullOrWhiteSpace(tokenUserName) ||
                !string.Equals(tokenUserName, userName, StringComparison.Ordinal))
            {
                ClearAuthCookies();
                return Ok(new { username = (string?)null });
            }

            return Ok(new { username = tokenUserName });
        }


    }
}
