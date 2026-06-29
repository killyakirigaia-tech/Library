using Microsoft.EntityFrameworkCore;
using LibraryDB.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace LibraryDB.Services
{
    public interface IUserService
    {
        Task<User> GetUserByIdAsync(int id);
        Task<List<User>> GetAllUsersAsync();
        Task<User> GetUserByEmailAsync(string email);
        Task<User> CreateUserAsync(User user);
        Task UpdateUserAsync(User user);
        Task DeleteUserAsync(int id);
        Task<bool> ValidateUserAsync(string email, string password);
    }

    public class UserService : IUserService
    {
        private readonly LibraryDbContext _context;

        public UserService(LibraryDbContext context)
        {
            _context = context;
        }

        public async Task<User> GetUserByIdAsync(int id)
        {
            return await _context.Users.FindAsync(id);
        }

        public async Task<List<User>> GetAllUsersAsync()
        {
            return await _context.Users.ToListAsync();
        }

        public async Task<User> GetUserByEmailAsync(string email)
        {
            return await _context.Users.FirstOrDefaultAsync(u => u.UserEmail == email);
        }

        public async Task<User> CreateUserAsync(User user)
        {
            _context.Users.Add(user);
            await _context.SaveChangesAsync();
            return user;
        }

        public async Task UpdateUserAsync(User user)
        {
            _context.Entry(user).State = EntityState.Modified;
            await _context.SaveChangesAsync();
        }

        public async Task DeleteUserAsync(int id)
        {
            var user = await _context.Users.FindAsync(id);
            if (user != null)
            {
                _context.Users.Remove(user);
                await _context.SaveChangesAsync();
            }
        }

        public async Task<bool> ValidateUserAsync(string email, string password)
        {
            var user = await GetUserByEmailAsync(email);
            return user != null && user.Password == password;
        }
    }

    public interface IProductService
    {
        Task<Product> GetProductByIdAsync(int id);
        Task<List<Product>> GetAllProductsAsync();
        Task<Product> GetProductByArticleAsync(string article);
        Task<Product> CreateProductAsync(Product product);
        Task UpdateProductAsync(Product product);
        Task DeleteProductAsync(int id);
        Task<bool> ReduceStockAsync(int productId, int quantity);
    }

    public class ProductService : IProductService
    {
        private readonly LibraryDbContext _context;

        public ProductService(LibraryDbContext context)
        {
            _context = context;
        }

        public async Task<Product> GetProductByIdAsync(int id)
        {
            return await _context.Products.FindAsync(id);
        }

        public async Task<List<Product>> GetAllProductsAsync()
        {
            return await _context.Products.ToListAsync();
        }

        public async Task<Product> GetProductByArticleAsync(string article)
        {
            return await _context.Products.FirstOrDefaultAsync(p => p.Article == article);
        }

        public async Task<Product> CreateProductAsync(Product product)
        {
            _context.Products.Add(product);
            await _context.SaveChangesAsync();
            return product;
        }

        public async Task UpdateProductAsync(Product product)
        {
            _context.Entry(product).State = EntityState.Modified;
            await _context.SaveChangesAsync();
        }

        public async Task DeleteProductAsync(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product != null)
            {
                _context.Products.Remove(product);
                await _context.SaveChangesAsync();
            }
        }

        public async Task<bool> ReduceStockAsync(int productId, int quantity)
        {
            var product = await GetProductByIdAsync(productId);
            if (product == null || product.Stock < quantity)
                return false;

            product.Stock -= quantity;
            await _context.SaveChangesAsync();
            return true;
        }
    }

    public interface IOrderService
    {
        Task<Order> GetOrderByIdAsync(int id);
        Task<List<Order>> GetAllOrdersAsync();
        Task<List<Order>> GetOrdersByUserAsync(int userId);
        Task<Order> CreateOrderAsync(Order order, List<(int productId, int quantity)> items);
        Task UpdateOrderStatusAsync(int orderId, string status);
        Task DeleteOrderAsync(int id);
        Task<decimal> GetOrderTotalAsync(int orderId);
        Task<List<OrderDetail>> GetOrderDetailsAsync(int orderId);
    }

    public class OrderService : IOrderService
    {
        private readonly LibraryDbContext _context;
        private readonly IProductService _productService;

        public OrderService(LibraryDbContext context, IProductService productService)
        {
            _context = context;
            _productService = productService;
        }

        public async Task<Order> GetOrderByIdAsync(int id)
        {
            return await _context.Orders
                .Include(o => o.OrderDetails)
                .ThenInclude(od => od.Product)
                .FirstOrDefaultAsync(o => o.OrderID == id);
        }

        public async Task<List<Order>> GetAllOrdersAsync()
        {
            return await _context.Orders
                .Include(o => o.OrderDetails)
                .ThenInclude(od => od.Product)
                .ToListAsync();
        }

        public async Task<List<Order>> GetOrdersByUserAsync(int userId)
        {
            return await _context.Orders
                .Where(o => o.UserID == userId)
                .Include(o => o.OrderDetails)
                .ThenInclude(od => od.Product)
                .ToListAsync();
        }

        public async Task<Order> CreateOrderAsync(Order order, List<(int productId, int quantity)> items)
        {
            // Проверка наличия товаров
            foreach (var item in items)
            {
                var product = await _productService.GetProductByIdAsync(item.productId);
                if (product == null)
                    throw new Exception($"Товар с ID {item.productId} не найден");

                if (product.Stock < item.quantity)
                    throw new Exception($"Недостаточно товара {product.ProductName} на складе");
            }

            // Создание заказа
            order.OrderDate = DateTime.Now;
            _context.Orders.Add(order);
            await _context.SaveChangesAsync();

            // Добавление деталей заказа и списание товаров
            foreach (var item in items)
            {
                var orderDetail = new OrderDetail
                {
                    OrderID = order.OrderID,
                    ProductID = item.productId,
                    Quantity = item.quantity
                };

                _context.OrderDetails.Add(orderDetail);
                await _productService.ReduceStockAsync(item.productId, item.quantity);
            }

            await _context.SaveChangesAsync();
            return order;
        }

        public async Task UpdateOrderStatusAsync(int orderId, string status)
        {
            var order = await _context.Orders.FindAsync(orderId);
            if (order != null)
            {
                order.Status = status;
                await _context.SaveChangesAsync();
            }
        }

        public async Task DeleteOrderAsync(int id)
        {
            var order = await _context.Orders.FindAsync(id);
            if (order != null)
            {
                _context.Orders.Remove(order);
                await _context.SaveChangesAsync();
            }
        }

        public async Task<decimal> GetOrderTotalAsync(int orderId)
        {
            var details = await _context.OrderDetails
                .Where(od => od.OrderID == orderId)
                .Include(od => od.Product)
                .ToListAsync();

            decimal total = 0;
            foreach (var detail in details)
            {
                total += detail.Product.Price * detail.Quantity;
            }
            return total;
        }

        public async Task<List<OrderDetail>> GetOrderDetailsAsync(int orderId)
        {
            return await _context.OrderDetails
                .Where(od => od.OrderID == orderId)
                .Include(od => od.Product)
                .ToListAsync();
        }
    }
}