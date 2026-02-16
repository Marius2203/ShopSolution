using System;
using System.Linq;
using System.Threading.Tasks;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Shop.Data;
using Shop.Data.Entities;
using Shop.Data.Services;

namespace Shop.App
{
    class Program
    {
        private static User? _currentUser;

        static async Task Main(string[] args)
        {
            Trace.Listeners.Add(new TextWriterTraceListener("application.log"));
            Trace.AutoFlush = true;

            using (var context = new ShopDbContext())
            {
                await context.Database.MigrateAsync();
                await SeedAdmin(context);
            }

            while (true)
            {
                if (_currentUser == null)
                {
                    await ShowLoginMenu();
                }
                else
                {
                    await ShowMainMenu();
                }
            }
        }

        private static async Task SeedAdmin(ShopDbContext context)
        {
            if (!await context.Users.AnyAsync())
            {
                var security = SecurityService.HashPassword("admin");
                context.Users.Add(new User
                {
                    Username = "admin",
                    PasswordHash = security.Hash,
                    PasswordSalt = security.Salt,
                    Role = "Admin"
                });
                await context.SaveChangesAsync();
            }
        }

        private static async Task ShowLoginMenu()
        {
            Console.WriteLine("\n--- LOGIN ---");
            Console.WriteLine("1. Login");
            Console.WriteLine("2. Exit");
            Console.Write("Option: ");
            var option = Console.ReadLine();

            if (option == "1")
            {
                Console.Write("Username: ");
                string username = Console.ReadLine() ?? "";
                Console.Write("Password: ");
                string password = Console.ReadLine() ?? "";

                using (var context = new ShopDbContext())
                {
                    var user = await context.Users.FirstOrDefaultAsync(u => u.Username == username);
                    if (user != null && SecurityService.VerifyPassword(password, user.PasswordHash, user.PasswordSalt))
                    {
                        _currentUser = user;
                        Trace.WriteLine($"[Login] User {user.Username} logged in.");
                    }
                    else
                    {
                        Console.WriteLine("Invalid credentials.");
                        Trace.WriteLine($"[Login Failed] for {username}.");
                    }
                }
            }
            else if (option == "2")
            {
                Environment.Exit(0);
            }
        }

        private static async Task ShowMainMenu()
        {
            Console.WriteLine($"\n--- MENU ({_currentUser!.Username}) ---");
            Console.WriteLine("1. View/Search Products");
            Console.WriteLine("2. Change My Password");

            if (_currentUser.Role == "Admin")
            {
                Console.WriteLine("3. Add Product");
                Console.WriteLine("4. Edit Product");
                Console.WriteLine("5. Delete Product");
                Console.WriteLine("6. View Users");
                Console.WriteLine("7. Add User");
                Console.WriteLine("8. Delete User");
            }

            Console.WriteLine("0. Logout");
            Console.Write("Option: ");
            var option = Console.ReadLine();

            switch (option)
            {
                case "1": await ViewProducts(); break;
                case "2": await ChangePassword(); break;
                case "3": if (_currentUser.Role == "Admin") await AddProduct(); break;
                case "4": if (_currentUser.Role == "Admin") await EditProduct(); break;
                case "5": if (_currentUser.Role == "Admin") await DeleteProduct(); break;
                
                case "6": if (_currentUser.Role == "Admin") await ViewUsers(); break;
                case "7": if (_currentUser.Role == "Admin") await AddUser(); break;
                case "8": if (_currentUser.Role == "Admin") await DeleteUser(); break;
                case "0": _currentUser = null; break;
            }
        }

        private static async Task ViewProducts()
        {
            Console.Write("Search (leave empty for all): ");
            string search = Console.ReadLine() ?? "";

            using (var context = new ShopDbContext())
            {
                var query = context.Products.Include(p => p.Category).AsQueryable();

                if (!string.IsNullOrWhiteSpace(search))
                {
                    query = query.Where(p => p.Name.Contains(search));
                }

                var products = await query.ToListAsync();
                Console.WriteLine("\n--- Products List ---");
                foreach (var p in products)
                {
                    Console.WriteLine($"ID: {p.Id} | Name: {p.Name} | Price: {p.Price} | Category: {p.Category?.Name}");
                }
            }
        }

        private static async Task AddProduct()
        {
            Console.Write("Name: ");
            string name = Console.ReadLine() ?? "";
            Console.Write("Price: ");
            decimal.TryParse(Console.ReadLine(), out decimal price);
            Console.Write("Category: ");
            string catName = Console.ReadLine() ?? "";

            if (string.IsNullOrWhiteSpace(name) || price <= 0) return;

            using (var context = new ShopDbContext())
            {
                var category = await context.Categories.FirstOrDefaultAsync(c => c.Name == catName);
                if (category == null)
                {
                    category = new Category { Name = catName };
                    context.Categories.Add(category);
                }

                context.Products.Add(new Product { Name = name, Price = price, Category = category });
                await context.SaveChangesAsync();
                Trace.WriteLine($"[Product] Added {name}.");
            }
        }

        private static async Task EditProduct()
        {
            Console.Write("ID to edit: ");
            if (int.TryParse(Console.ReadLine(), out int id))
            {
                using (var context = new ShopDbContext())
                {
                    var product = await context.Products.FindAsync(id);
                    if (product != null)
                    {
                        Console.Write($"New Name ({product.Name}): ");
                        string name = Console.ReadLine() ?? "";
                        if (!string.IsNullOrWhiteSpace(name)) product.Name = name;

                        Console.Write($"New Price ({product.Price}): ");
                        string priceStr = Console.ReadLine() ?? "";
                        if (decimal.TryParse(priceStr, out decimal price)) product.Price = price;

                        await context.SaveChangesAsync();
                        Console.WriteLine("Product updated.");
                        Trace.WriteLine($"[Product] Updated ID {id}.");
                    }
                }
            }
        }

        private static async Task DeleteProduct()
        {
            Console.Write("ID to delete: ");
            if (int.TryParse(Console.ReadLine(), out int id))
            {
                using (var context = new ShopDbContext())
                {
                    var product = await context.Products.FindAsync(id);
                    if (product != null)
                    {
                        context.Products.Remove(product);
                        await context.SaveChangesAsync();
                        Console.WriteLine("Deleted.");
                        Trace.WriteLine($"[Product] Deleted ID {id}.");
                    }
                }
            }
        }

        private static async Task AddUser()
        {
            Console.Write("Username: ");
            string username = Console.ReadLine() ?? "";
            Console.Write("Password: ");
            string password = Console.ReadLine() ?? "";
            Console.Write("Role (Admin/User): ");
            string role = Console.ReadLine() ?? "User";

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password)) return;

            var security = SecurityService.HashPassword(password);

            using (var context = new ShopDbContext())
            {
                if (await context.Users.AnyAsync(u => u.Username == username))
                {
                    Console.WriteLine("Exists.");
                    return;
                }

                context.Users.Add(new User
                {
                    Username = username,
                    PasswordHash = security.Hash,
                    PasswordSalt = security.Salt,
                    Role = role
                });
                await context.SaveChangesAsync();
                Trace.WriteLine($"[User] Created {username}.");
            }
        }

        private static async Task DeleteUser()
        {
            Console.Write("Username to delete: ");
            string username = Console.ReadLine() ?? "";

            if (username == "admin")
            {
                Console.WriteLine("Cannot delete main admin.");
                return;
            }

            using (var context = new ShopDbContext())
            {
                var user = await context.Users.FirstOrDefaultAsync(u => u.Username == username);
                if (user != null)
                {
                    context.Users.Remove(user);
                    await context.SaveChangesAsync();
                    Console.WriteLine("User deleted.");
                    Trace.WriteLine($"[User] Deleted {username}.");
                }
            }
        }

        private static async Task ChangePassword()
        {
            Console.Write("New Password: ");
            string newPass = Console.ReadLine() ?? "";
            if (string.IsNullOrWhiteSpace(newPass)) return;

            var security = SecurityService.HashPassword(newPass);

            using (var context = new ShopDbContext())
            {
                var user = await context.Users.FindAsync(_currentUser!.Id);
                if (user != null)
                {
                    user.PasswordHash = security.Hash;
                    user.PasswordSalt = security.Salt;
                    await context.SaveChangesAsync();
                    _currentUser = user;
                    Console.WriteLine("Password changed.");
                    Trace.WriteLine($"[User] Password changed for {user.Username}.");
                }
            }
        }

        
        private static async Task ViewUsers()
        {
            using (var context = new ShopDbContext())
            {
                var users = await context.Users.ToListAsync();
                Console.WriteLine("\n--- Users List ---");
                foreach (var u in users)
                {
                    Console.WriteLine($"ID: {u.Id} | Username: {u.Username} | Role: {u.Role}");
                }
                Console.WriteLine("Press any key...");
                Console.ReadKey();
            }
        }
    }
}