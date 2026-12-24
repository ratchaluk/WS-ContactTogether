# ข้อมูลพนักงานตาม id (`GET /UserManagement/GetEmployeeById`) สำหรับ Frontend

ใช้โหลดข้อมูลพนักงาน **คนใดก็ได้** มาแสดงหรือใส่ฟอร์มแก้ไขในหน้า admin
แล้วบันทึกด้วย `PUT /UserManagement/UpdateEmployee` ([UpdateEmployee.md](UpdateEmployee.md))
ถ้าต้องการข้อมูลของคนที่ login อยู่ ใช้ `GetEmployeeProfile` ([GetEmployeeProfile.md](GetEmployeeProfile.md)) แทน

> อ้างอิงโค้ด: `Controllers/UserManagementController.cs` (`GetEmployeeById`), `Dtos/EmployeeResponse.cs`

---

## 1. ภาพรวม

| | |
|---|---|
| Method | `GET` |
| Auth | **ต้องใช้ token**: `Authorization: Bearer <token>` |
| Query | `id` (บังคับ) = `TblEmployee.Id` เช่น `id` จาก `GET /ListOfValues/GetEmployee` ส่งตามที่ได้มา (ตัวพิมพ์ต้องตรง) |
| Backend (dev) | `http://localhost:5018/UserManagement/GetEmployeeById?id=…` |
| URL จาก Next.js | `/api/backend/UserManagement/GetEmployeeById?id=…` |

## 2. Response

**200:** object รูปแบบเดียวกับ `GetEmployeeProfile` ทุก field (ไม่มีรหัสผ่าน)
ความหมายของแต่ละ field, วันที่แบบเดือนขึ้นก่อน และการแปลง id เป็นชื่อ ดู [GetEmployeeProfile.md](GetEmployeeProfile.md) ข้อ 2–3

- **ได้ทั้งคนที่เปิดและปิดใช้งาน** (`isEnable` = `"T"` / `"F"`) เพื่อให้เปิดกลับได้
- มี `groups` (กลุ่มของพนักงาน เพิ่มเมื่อ 30 พ.ย. 2026) ใช้เป็นค่าเริ่มต้นของช่องกลุ่ม แล้วส่งกลับเป็น `groupIds` ([UpdateEmployee.md](UpdateEmployee.md) ข้อ 2.4)
- ใช้ object นี้เป็นค่าเริ่มต้นของฟอร์มแก้ไขได้ แต่ **ต้องแปลงวันที่เป็น ISO ก่อนส่งให้ `UpdateEmployee`** ([UpdateEmployee.md](UpdateEmployee.md) ข้อ 2.2)

| HTTP | เมื่อไร | Body |
|---|---|---|
| 200 | พบพนักงาน | ข้อ 2 |
| 400 | ไม่ส่ง `id` | ProblemDetails (`errors.id`) |
| 401 | ไม่มี token, token หมดอายุ หรือ logout แล้ว | ว่าง |
| 403 | บทบาทไม่มีสิทธิ์หน้า `Employee` (ข้อมูลของตัวเองเรียกได้เสมอ) เมื่อเปิด `Permissions:Enforce` ([Permission.md](Permission.md)) | `{ "statusCode": 403, "message": "ไม่มีสิทธิ์ใช้งานส่วนนี้" }` |
| 404 | ไม่มีพนักงาน `id` นี้ | `{ "statusCode": 404, "message": "ไม่พบข้อมูลพนักงาน" }` |

## 3. โค้ดตัวอย่าง (TypeScript)

```ts
// EmployeeResponse มีอยู่แล้วใน types/employee.ts
export async function fetchEmployeeById(id: string, token: string): Promise<EmployeeResponse> {
  const res = await fetch(`/api/backend/UserManagement/GetEmployeeById?id=${encodeURIComponent(id)}`, {
    headers: { Authorization: `Bearer ${token}` },
  });
  if (res.status === 404) throw new Error("ไม่พบข้อมูลพนักงาน");
  if (!res.ok) throw new Error(`โหลดข้อมูลพนักงานไม่สำเร็จ (${res.status})`);
  return res.json();
}
```
