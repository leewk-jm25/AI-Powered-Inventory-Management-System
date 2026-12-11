using InventoryManager.Models;

namespace InventoryManager.Data;

public static class SeedData
{
    public static void Initialize(AppDbContext db)
    {
        db.Database.EnsureCreated();
        if (!db.Categories.Any()) AddSamples(db);

        if (!db.Categories.Any(c => c.Name == Category.DefaultName))
        {
            db.Categories.Add(new Category { Name = Category.DefaultName });
            db.SaveChanges();
        }
    }

    private static void AddSamples(AppDbContext db)
    {
        var desktop_pc = new Category { Name = "Desktop PC" };
        var disk_drive = new Category { Name = "Disk Drive" };
        var graphic_card = new Category { Name = "Graphic Card" };
        var laptop = new Category { Name = "Laptop" };
        var memory = new Category { Name = "Memory" };
        var processor = new Category { Name = "Processor" };
        db.Categories.AddRange(desktop_pc, disk_drive, graphic_card, laptop, memory, processor);

        var glocomp = new Supplier { Name = "Glocomp Systems (M) Sdn Bhd", Email = "info@glocomp.net", Phone = "0376521188", Country = "Malaysia", Address = "First Avenue, Bandar Utama, 47800 Petaling Jaya, Selangor", LeadTime = 28 };
        var ingram = new Supplier { Name = "Ingram Micro Asia Pte. Ltd.", Email = "salesenquiries.sg@ingrammicro.com", Phone = "+6562980888", Country = "Singapore", Address = "205, Kallang Bahru, Singapore 339341", LeadTime = 14 };
        var mlink = new Supplier { Name = "M-Link System (M) Sdn Bhd", Email = "sales@mlink.com.my", Phone = "0361430888", Country = "Malaysia", Address = "Lot 36335, Jalan TUDM, Kampung Baru Subang, Seksyen U6, 40150, Shah Alam, Selangor, Malaysia", LeadTime = 7 };
        var mouser = new Supplier { Name = "Mouser Electronics Pte. Ltd.", Email = "singapore@mouser.com", Phone = "+6567889233", Country = "Singapore", Address = "Tampines Plaza 2 #04-02, 5 Tampines Central 1, Singapore 529541", LeadTime = 14 };
        var vstecs = new Supplier { Name = "VSTECS Berhad", Email = "enquiry@vstecs.com.my", Phone = "0362868222", Country = "Malaysia", Address = "Lot 3, Jalan Teknologi 3/5, Taman Sains Selangor, Kota Damansara, 47810 Petaling Jaya, Selangor, Malaysia.", LeadTime = 14 };
        db.Suppliers.AddRange(glocomp, ingram, mlink, mouser, vstecs);

        db.Inventory.AddRange(
            new InventoryItem { Sku = "PRO-002", Name = "AMD Ryzen 7 9850X3D", Category = processor, Supplier = mouser, Quantity = 20, MinQuantity = 10, Price = 2499.00m, Barcode = "100-000001973" },
            new InventoryItem { Sku = "LAP-004", Name = "Apple MacBook Air", Category = laptop, Supplier = vstecs, Quantity = 100, MinQuantity = 50, Price = 4999.00m, Barcode = "A3448" },
            new InventoryItem { Sku = "LAP-003", Name = "Apple MacBook Neo", Category = laptop, Supplier = vstecs, Quantity = 100, MinQuantity = 50, Price = 2999.00m, Barcode = "A3404" },
            new InventoryItem { Sku = "DES-002", Name = "Apple iMac", Category = desktop_pc, Supplier = vstecs, Quantity = 50, MinQuantity = 25, Price = 6499.00m, Barcode = "A3589" },
            new InventoryItem { Sku = "PRO-001", Name = "Intel Core Ultra 7 270K Plus", Category = processor, Supplier = mouser, Quantity = 50, MinQuantity = 20, Price = 1399.00m, Barcode = "BX80768270K" },
            new InventoryItem { Sku = "MEM-001", Name = "Lexar DDR5 16GB Desktop Memory", Category = memory, Supplier = ingram, Quantity = 20, MinQuantity = 10, Price = 1299.00m, Barcode = "LD5U16G56C46ST-BGS" },
            new InventoryItem { Sku = "LAP-001", Name = "Microsoft Surface Laptop 15", Category = laptop, Supplier = mlink, Quantity = 100, MinQuantity = 20, Price = 5999.00m, Barcode = "EP2-77807" },
            new InventoryItem { Sku = "LAP-002", Name = "Microsoft Surface Pro 12", Category = laptop, Supplier = mlink, Quantity = 100, MinQuantity = 50, Price = 5699.00m, Barcode = "EP2-75506" },
            new InventoryItem { Sku = "DES-001", Name = "Microsoft Surface Studio", Category = desktop_pc, Supplier = mlink, Quantity = 20, MinQuantity = 10, Price = 11999.00m, Barcode = "SBG-00001" },
            new InventoryItem { Sku = "GRA-002", Name = "NVIDIA GeForce RTX 3080 Founders Edition", Category = graphic_card, Supplier = glocomp, Quantity = 20, MinQuantity = 10, Price = 3399.00m, Barcode = "GA102-200-KD-A1" },
            new InventoryItem { Sku = "GRA-001", Name = "NVIDIA GeForce RTX 4090 Founders Edition", Category = graphic_card, Supplier = glocomp, Quantity = 20, MinQuantity = 10, Price = 8399.00m, Barcode = "AD102-300-A1" },
            new InventoryItem { Sku = "DIS-001", Name = "Seagate One Touch SSD 1TB", Category = disk_drive, Supplier = ingram, Quantity = 150, MinQuantity = 100, Price = 399.00m, Barcode = "STKG1000400" });

        db.Users.AddRange(
            new User { Name = "ADMIN", Email = "admin@ims.com", Password = "AQAAAAIAAYagAAAAEHKoyjUnNeV/9rvueg050H+/QW/jjycX0dERu/j7sdsYckINvvKkdSAsisA8DtpMPg==", Role = "Admin" });

        db.SaveChanges();
    }
}
