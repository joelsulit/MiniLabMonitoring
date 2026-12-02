using System.Data;
using MiniLabMonitoring.Data;
using MiniLabMonitoring.Models;
using static MiniLabMonitoring.Data.Sql;

namespace MiniLabMonitoring.Repositories;

// [OOP: Structure] REPOSITORY LAYER: all SQL for equipment and its status history.
// InsertAsync saves the equipment AND its first status row in ONE transaction: both are saved, or neither.
public class EquipmentRepository
{
    public Task<DataTable> SearchAsync(string? q, int? categoryId, int? labId, string? condition, string? availability, int[]? labIds) =>
        TableAsync("""
            SELECT e.equipment_id AS id, e.asset_tag AS "Asset Tag", e.equipment_name AS "Equipment",
                   c.category_name AS "Category", COALESCE(e.brand, '') AS "Brand", COALESCE(e.model, '') AS "Model",
                   COALESCE(e.serial_number, '') AS "Serial Number", COALESCE(e.specifications, '') AS "Specifications",
                   l.laboratory_name AS "Laboratory",
                   COALESCE(cs.physical_condition, '') AS "Condition", COALESCE(cs.availability, '') AS "Availability",
                   COALESCE(cs.remarks, '') AS "Status Remarks",
                   COALESCE(to_char(cs.updated_at, 'YYYY-MM-DD HH24:MI'), '') AS "Last Updated",
                   COALESCE(to_char(e.acquisition_date, 'YYYY-MM-DD'), '') AS "Acquired", e.purchase_cost AS "Cost"
            FROM equipment e
            JOIN equipment_categories c ON c.category_id = e.category_id
            JOIN laboratories l ON l.laboratory_id = e.laboratory_id
            LEFT JOIN v_current_equipment_status cs ON cs.equipment_id = e.equipment_id
            WHERE (@labs::int[] IS NULL OR e.laboratory_id = ANY(@labs))
              AND (@cat::int IS NULL OR e.category_id = @cat)
              AND (@lab::int IS NULL OR e.laboratory_id = @lab)
              AND (@cond::text IS NULL OR cs.physical_condition = @cond)
              AND (@avail::text IS NULL OR cs.availability = @avail)
              AND (@q::text IS NULL OR e.asset_tag ILIKE @q OR e.equipment_name ILIKE @q OR COALESCE(e.brand, '') ILIKE @q
                   OR COALESCE(e.model, '') ILIKE @q OR COALESCE(e.serial_number, '') ILIKE @q OR COALESCE(e.specifications, '') ILIKE @q)
            ORDER BY l.laboratory_name, e.asset_tag
            """, P("labs", labIds), P("cat", categoryId), P("lab", labId), P("cond", condition), P("avail", availability), P("q", q));

    public Task<DataTable> GetDetailAsync(int id) =>
        TableAsync("""
            SELECT e.equipment_id AS id, e.asset_tag AS "Asset Tag", e.equipment_name AS "Equipment", c.category_name AS "Category",
                   COALESCE(e.brand, '') AS "Brand", COALESCE(e.model, '') AS "Model", COALESCE(e.serial_number, '') AS "Serial Number",
                   l.laboratory_name AS "Laboratory", COALESCE(cs.physical_condition, '') AS "Condition",
                   COALESCE(cs.availability, '') AS "Availability",
                   COALESCE(to_char(e.acquisition_date, 'YYYY-MM-DD'), '') AS "Acquired",
                   COALESCE(e.purchase_cost::text, '') AS "Purchase Cost",
                   to_char(e.registered_at, 'YYYY-MM-DD') AS "Registered",
                   COALESCE(e.specifications, '') AS "Specifications", COALESCE(e.remarks, '') AS "Remarks"
            FROM equipment e
            JOIN equipment_categories c ON c.category_id = e.category_id
            JOIN laboratories l ON l.laboratory_id = e.laboratory_id
            LEFT JOIN v_current_equipment_status cs ON cs.equipment_id = e.equipment_id
            WHERE e.equipment_id = @id
            """, P("id", id));

    public async Task<Equipment?> GetByIdAsync(int id)
    {
        var t = await TableAsync("""
            SELECT equipment_id, asset_tag, equipment_name, category_id, brand, model, serial_number, specifications, laboratory_id,
                   acquisition_date, purchase_cost, remarks, registered_at
            FROM equipment WHERE equipment_id = @id
            """, P("id", id));
        if (t.Rows.Count == 0) return null;
        var r = t.Rows[0];
        return new Equipment
        {
            EquipmentId = ColInt(r, "equipment_id"), AssetTag = ColStr(r, "asset_tag")!, EquipmentName = ColStr(r, "equipment_name")!,
            CategoryId = ColInt(r, "category_id"), Brand = ColStr(r, "brand"), Model = ColStr(r, "model"),
            SerialNumber = ColStr(r, "serial_number"), Specifications = ColStr(r, "specifications"), LaboratoryId = ColInt(r, "laboratory_id"),
            AcquisitionDate = ColDate(r, "acquisition_date"), PurchaseCost = ColDec(r, "purchase_cost"),
            Remarks = ColStr(r, "remarks"), RegisteredAt = ColStamp(r, "registered_at") ?? DateTime.Now
        };
    }

    public Task<bool> AssetTagExistsAsync(string tag, int excludeId) =>
        ScalarAsync<bool>("SELECT EXISTS (SELECT 1 FROM equipment WHERE LOWER(asset_tag) = LOWER(@t) AND equipment_id <> @id)", P("t", tag), P("id", excludeId));

    /// <summary>Saves the equipment and its first status record together (one transaction).</summary>
    public Task<int> InsertAsync(Equipment e, string condition, string availability, string? statusRemarks, int userId) =>
        DatabaseConnection.InTransactionAsync(async (conn, tx) =>
        {
            int id = await ScalarAsync<int>(conn, tx, """
                INSERT INTO equipment (asset_tag, equipment_name, category_id, brand, model, serial_number, specifications, laboratory_id,
                                       acquisition_date, purchase_cost, remarks, registered_by)
                VALUES (@tag, @name, @cat, @brand, @model, @serial, @specs, @lab, @acq, @cost, @rem, @by)
                RETURNING equipment_id
                """, P("tag", e.AssetTag), P("name", e.EquipmentName), P("cat", e.CategoryId), P("brand", e.Brand), P("model", e.Model),
                P("serial", e.SerialNumber), P("specs", e.Specifications), P("lab", e.LaboratoryId), P("acq", e.AcquisitionDate), P("cost", e.PurchaseCost),
                P("rem", e.Remarks), P("by", userId));
            await ExecAsync(conn, tx, """
                INSERT INTO equipment_status (equipment_id, physical_condition, availability, remarks, updated_by)
                VALUES (@id, @c, @a, @r, @u)
                """, P("id", id), P("c", condition), P("a", availability), P("r", statusRemarks ?? "Initial status at registration"), P("u", userId));
            await ActivityLogRepository.LogAsync(conn, tx, "EQUIPMENT_REGISTERED", "equipment", id, e.LaboratoryId, null, e.AssetTag,
                $"Registered {e.AssetTag} - {e.EquipmentName}");
            return id;
        });

    public Task UpdateAsync(Equipment e) =>
        DatabaseConnection.RunInTransactionAsync(async (conn, tx) =>
        {
            await ExecAsync(conn, tx, """
                UPDATE equipment SET asset_tag = @tag, equipment_name = @name, category_id = @cat, brand = @brand, model = @model,
                       serial_number = @serial, specifications = @specs, laboratory_id = @lab, acquisition_date = @acq, purchase_cost = @cost, remarks = @rem
                WHERE equipment_id = @id
                """, P("tag", e.AssetTag), P("name", e.EquipmentName), P("cat", e.CategoryId), P("brand", e.Brand), P("model", e.Model),
                P("serial", e.SerialNumber), P("specs", e.Specifications), P("lab", e.LaboratoryId), P("acq", e.AcquisitionDate), P("cost", e.PurchaseCost),
                P("rem", e.Remarks), P("id", e.EquipmentId));
            await ActivityLogRepository.LogAsync(conn, tx, "EQUIPMENT_UPDATED", "equipment", e.EquipmentId, e.LaboratoryId, null, null,
                $"Updated {e.AssetTag} - {e.EquipmentName}");
        });

    public async Task<(int Reports, int Maintenance)> CountDependenciesAsync(int id)
    {
        int reports = await ScalarAsync<int>("SELECT COUNT(*) FROM technical_reports WHERE equipment_id = @id", P("id", id));
        int maint = await ScalarAsync<int>("SELECT COUNT(*) FROM maintenance_records WHERE equipment_id = @id", P("id", id));
        return (reports, maint);
    }

    public Task DeleteAsync(Equipment e) =>
        DatabaseConnection.RunInTransactionAsync(async (conn, tx) =>
        {
            await ExecAsync(conn, tx, "DELETE FROM equipment WHERE equipment_id = @id", P("id", e.EquipmentId));
            await ActivityLogRepository.LogAsync(conn, tx, "EQUIPMENT_DELETED", "equipment", e.EquipmentId, e.LaboratoryId, e.AssetTag, null,
                $"Deleted {e.AssetTag} - {e.EquipmentName}");
        });

    /// <summary>Adds a NEW status row; older rows are kept as history.</summary>
    public Task UpdateStatusAsync(int equipmentId, int labId, string condition, string availability, string? remarks, int userId) =>
        DatabaseConnection.RunInTransactionAsync(async (conn, tx) =>
        {
            var old = await TableAsync("SELECT physical_condition, availability FROM v_current_equipment_status WHERE equipment_id = @id", P("id", equipmentId));
            string oldText = old.Rows.Count == 0 ? "(none)" : $"{old.Rows[0]["physical_condition"]} / {old.Rows[0]["availability"]}";
            await ExecAsync(conn, tx, """
                INSERT INTO equipment_status (equipment_id, physical_condition, availability, remarks, updated_by)
                VALUES (@id, @c, @a, @r, @u)
                """, P("id", equipmentId), P("c", condition), P("a", availability), P("r", remarks), P("u", userId));
            await ActivityLogRepository.LogAsync(conn, tx, "EQUIPMENT_STATUS_CHANGED", "equipment", equipmentId, labId, oldText, $"{condition} / {availability}");
        });

    public Task<DataTable> GetStatusHistoryAsync(int equipmentId) =>
        TableAsync("""
            SELECT to_char(s.updated_at, 'YYYY-MM-DD HH24:MI') AS "Date", s.physical_condition AS "Condition",
                   s.availability AS "Availability", COALESCE(s.remarks, '') AS "Remarks",
                   COALESCE(u.first_name || ' ' || u.last_name, '(unknown)') AS "Updated By"
            FROM equipment_status s LEFT JOIN users u ON u.user_id = s.updated_by
            WHERE s.equipment_id = @id ORDER BY s.updated_at DESC, s.status_id DESC
            """, P("id", equipmentId));

    public Task<List<LookupItem>> GetCategoriesAsync() =>
        LookupAsync("SELECT category_id, category_name FROM equipment_categories ORDER BY category_name");

    public Task AddCategoryAsync(string name, string? description) =>
        DatabaseConnection.RunInTransactionAsync(async (conn, tx) =>
        {
            int id = await ScalarAsync<int>(conn, tx, "INSERT INTO equipment_categories (category_name, description) VALUES (@n, @d) RETURNING category_id",
                P("n", name), P("d", description));
            await ActivityLogRepository.LogAsync(conn, tx, "CATEGORY_CREATED", "category", id, null, null, name);
        });

    /// <summary>Equipment for combo boxes: "TAG - Name (COMLAB 1)". excludeLabId hides equipment already in that laboratory.</summary>
    public Task<List<LookupItem>> GetEquipmentLookupAsync(int[]? labIds, int? excludeLabId) =>
        LookupAsync("""
            SELECT e.equipment_id, e.asset_tag || ' - ' || e.equipment_name || ' (' || l.laboratory_name || ')'
            FROM equipment e JOIN laboratories l ON l.laboratory_id = e.laboratory_id
            WHERE (@labs::int[] IS NULL OR e.laboratory_id = ANY(@labs))
              AND (@ex::int IS NULL OR e.laboratory_id <> @ex)
            ORDER BY l.laboratory_name, e.asset_tag
            """, P("labs", labIds), P("ex", excludeLabId));

    public Task<int> GetLabIdAsync(int equipmentId) =>
        ScalarAsync<int>("SELECT laboratory_id FROM equipment WHERE equipment_id = @id", P("id", equipmentId));
}
