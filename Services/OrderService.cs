using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AutoMapper;
using ReactPharmacyPortal.DTOs;
using ReactPharmacyPortal.Interfaces.Repositories;
using ReactPharmacyPortal.Interfaces.Services;
using ReactPharmacyPortal.Models;
using ReactPharmacyPortal.Enums;

namespace ReactPharmacyPortal.Services
{
    public class OrderService : IOrderService
    {
        private readonly IOrderRepository _repo;
        private readonly IUserRepository _userRepo;
        private readonly IAddressRepository _addressRepo;
        private readonly IPrescriptionRepository _prescriptionRepo;
        private readonly IMedicineRepository _medicineRepo;
        private readonly IMapper _mapper;

        public OrderService(IOrderRepository repo, IUserRepository userRepo, IAddressRepository addressRepo, IPrescriptionRepository prescriptionRepo, IMedicineRepository medicineRepo, IMapper mapper)
        {
            _repo = repo;
            _userRepo = userRepo;
            _addressRepo = addressRepo;
            _prescriptionRepo = prescriptionRepo;
            _medicineRepo = medicineRepo;
            _mapper = mapper;
        }

        // Get all orders sorted by creation date (newest first)
        public async Task<IEnumerable<OrderDto>> GetAllAsync()
        {
            var orders = await _repo.GetAllAsync();
            var sortedOrders = orders.OrderByDescending(o => o.CreatedAt).ToList();
            return _mapper.Map<IEnumerable<OrderDto>>(sortedOrders);
        }

        // Get a specific order by ID with validation
        public async Task<OrderDto> GetByIdAsync(int id)
        {
            if (id <= 0)
                throw new ArgumentException("Order ID must be greater than zero");

            var order = await _repo.GetByIdAsync(id);
            if (order == null)
                return null;

            return _mapper.Map<OrderDto>(order);
        }

        // Get all orders for a specific user
        public async Task<IEnumerable<OrderDto>> GetByUserIdAsync(int userId)
        {
            if (userId <= 0)
                throw new ArgumentException("User ID must be greater than zero");

            var user = await _userRepo.GetByIdAsync(userId);
            if (user == null)
                throw new ArgumentException($"User with ID {userId} not found");

            var orders = await _repo.GetByUserIdAsync(userId);
            var userOrders = orders.OrderByDescending(o => o.CreatedAt).ToList();
            return _mapper.Map<IEnumerable<OrderDto>>(userOrders);
        }

        // Create a new order with validation (user, address, items)
        public async Task<OrderDto> CreateAsync(CreateOrderDto orderDto)
        {
            var user = await _userRepo.GetByIdAsync(orderDto.UserId);
            if (user == null)
                throw new ArgumentException($"User with ID {orderDto.UserId} not found");

            var address = await _addressRepo.GetByIdAsync(orderDto.AddressId);
            if (address == null)
                throw new ArgumentException($"Address with ID {orderDto.AddressId} not found");

            if (orderDto.PrescriptionId.HasValue)
            {
                var prescription = await _prescriptionRepo.GetByIdAsync(orderDto.PrescriptionId.Value);
                if (prescription == null)
                    throw new ArgumentException($"Prescription with ID {orderDto.PrescriptionId} not found");
            }

            if (orderDto.OrderItems == null || !orderDto.OrderItems.Any())
                throw new ArgumentException("Order must contain at least one item");

            var order = _mapper.Map<Order>(orderDto);
            order.Status = OrderStatus.Pending;
            order.CreatedAt = DateTime.UtcNow;
            
            // Calculate total amount and set order item prices
            decimal totalAmount = 0;
            var orderItems = new List<OrderItem>();
            
            foreach (var itemDto in orderDto.OrderItems)
            {
                var medicine = await _medicineRepo.GetByIdAsync(itemDto.MedicineId);
                if (medicine != null)
                {
                    // Check if sufficient stock is available
                    if (medicine.Stock < itemDto.Quantity)
                        throw new InvalidOperationException($"Insufficient stock for {medicine.Name}. Available: {medicine.Stock}, Requested: {itemDto.Quantity}");
                    
                    // Reduce stock
                    medicine.Stock -= itemDto.Quantity;
                    await _medicineRepo.UpdateAsync(medicine);
                    
                    var orderItem = new OrderItem
                    {
                        MedicineId = itemDto.MedicineId,
                        Quantity = itemDto.Quantity,
                        Price = medicine.Price
                    };
                    orderItems.Add(orderItem);
                    totalAmount += medicine.Price * itemDto.Quantity;
                }
            }
            
            order.OrderItems = orderItems;
            order.TotalAmount = totalAmount;
            
            var createdOrder = await _repo.CreateAsync(order);
            return _mapper.Map<OrderDto>(createdOrder);
        }

        // Update order status (Pending, Processing, Delivered)
        public async Task UpdateStatusAsync(int id, UpdateOrderStatusDto statusDto)
        {
            var existingOrder = await _repo.GetByIdAsync(id);
            if (existingOrder == null)
                throw new ArgumentException("Order not found");

            existingOrder.Status = statusDto.Status;
            await _repo.UpdateAsync(existingOrder);
        }

        // Delete an order (only if status is Pending)
        public async Task DeleteAsync(int id)
        {
            var order = await _repo.GetByIdAsync(id);
            if (order == null)
                throw new ArgumentException("Order not found");

            if (order.Status != OrderStatus.Pending)
                throw new InvalidOperationException("Only pending orders can be deleted");

            await _repo.DeleteAsync(id);
        }

        // Get orders filtered by status
        public async Task<IEnumerable<OrderDto>> GetByStatusAsync(OrderStatus status)
        {
            var orders = await _repo.GetAllAsync();
            var filtered = orders.Where(o => o.Status == status).ToList();
            return _mapper.Map<IEnumerable<OrderDto>>(filtered);
        }

        // Calculate total amount for an order
        public async Task<decimal> CalculateOrderTotalAsync(int orderId)
        {
            var order = await _repo.GetByIdAsync(orderId);
            if (order == null)
                throw new ArgumentException("Order not found");

            return order.TotalAmount ?? 0;
        }

        // Recalculate and update total amounts for all orders
        public async Task RecalculateAllOrderTotalsAsync()
        {
            var orders = await _repo.GetAllAsync();
            
            foreach (var order in orders)
            {
                if (order.OrderItems != null && order.OrderItems.Any())
                {
                    decimal totalAmount = 0;
                    bool needsUpdate = false;
                    
                    foreach (var item in order.OrderItems)
                    {
                        if (item.Price <= 0)
                        {
                            if (item.Medicine != null)
                            {
                                item.Price = item.Medicine.Price;
                            }
                            else
                            {
                                // Fallback: fetch medicine price directly
                                var medicine = await _medicineRepo.GetByIdAsync(item.MedicineId);
                                if (medicine != null)
                                {
                                    item.Price = medicine.Price;
                                }
                            }
                            needsUpdate = true;
                        }
                        totalAmount += item.Price * item.Quantity;
                    }
                    
                    if (needsUpdate || order.TotalAmount != totalAmount)
                    {
                        // Get fresh order instance to avoid tracking conflicts
                        var orderToUpdate = await _repo.GetByIdAsync(order.OrderId);
                        if (orderToUpdate != null)
                        {
                            // Update OrderItem prices
                            foreach (var item in orderToUpdate.OrderItems)
                            {
                                if (item.Price <= 0)
                                {
                                    if (item.Medicine != null)
                                    {
                                        item.Price = item.Medicine.Price;
                                    }
                                    else
                                    {
                                        // Fallback: fetch medicine price directly
                                        var medicine = await _medicineRepo.GetByIdAsync(item.MedicineId);
                                        if (medicine != null)
                                        {
                                            item.Price = medicine.Price;
                                        }
                                    }
                                }
                            }
                            orderToUpdate.TotalAmount = totalAmount;
                            await _repo.UpdateAsync(orderToUpdate);
                        }
                    }
                }
            }
        }
    }
}