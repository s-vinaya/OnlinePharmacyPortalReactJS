using Microsoft.EntityFrameworkCore;
using ReactPharmacyPortal.Data;
using ReactPharmacyPortal.Interfaces.Repositories;
using ReactPharmacyPortal.Models;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ReactPharmacyPortal.Repositories
{
    public class MedicineRepository : IMedicineRepository
    {
        private readonly PharmacyDbContext _context;
        public MedicineRepository(PharmacyDbContext context) => _context = context;

        public async Task<IEnumerable<Medicine>> GetAllAsync() =>
            await _context.Medicines.Include(m => m.MedicineCategory).AsNoTracking().ToListAsync();

        public async Task<Medicine> GetByIdAsync(int id) =>
            await _context.Medicines.Include(m => m.MedicineCategory)
                                    .FirstOrDefaultAsync(m => m.MedicineId == id);

        public async Task<IEnumerable<Medicine>> GetByCategoryAsync(int categoryId) =>
            await _context.Medicines.Where(m => m.CategoryId == categoryId).AsNoTracking().ToListAsync();

        public async Task<IEnumerable<Medicine>> SearchByNameAsync(string name) =>
            await _context.Medicines.Where(m => m.Name.Contains(name)).AsNoTracking().ToListAsync();

        public async Task<Medicine> CreateAsync(Medicine medicine)
        {
            await _context.Medicines.AddAsync(medicine);
            await _context.SaveChangesAsync();
            return medicine;
        }

        public async Task AddAsync(Medicine medicine) => await _context.Medicines.AddAsync(medicine);

        public async Task UpdateAsync(Medicine medicine)
        {
            _context.Medicines.Update(medicine);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var m = await _context.Medicines.FindAsync(id);
            if (m != null)
            {
                _context.Medicines.Remove(m);
                await _context.SaveChangesAsync();
            }
        }

        public async Task SaveChangesAsync() => await _context.SaveChangesAsync();
    }
}
