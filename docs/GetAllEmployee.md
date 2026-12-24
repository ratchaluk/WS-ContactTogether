# รายชื่อผู้ใช้งานทั้งหมด (`GET /UserManagement/GetAllEmployee`) สำหรับ Frontend

ใช้ทำตาราง **ผู้ใช้งาน** ในหน้าผู้ดูแลระบบ ได้ Username, ชื่อ, ตำแหน่ง, บทบาท ครบใน **request เดียวต่อหน้า**
แทนการเรียก `GetEmployee` แล้วตามด้วย `GetEmployeeById` ทีละคน

> อ้างอิงโค้ด: `Controllers/UserManagementController.cs` (`GetAllEmployee`), `Dtos/EmployeeListRequest.cs`, `Dtos/EmployeeListItemResponse.cs`
>
> **ปรับ 30 พ.ย. 2026 (รอบ 3):** เพิ่ม `groups` ในแต่ละแถว และตัวกรอง `GroupId` ของเดิมไม่เปลี่ยน
>
> **ปรับ 30 พ.ย. 2026 (รอบ 2):** เพิ่ม `UserName`, `Firstname`, `Lastname` ค้นแยกช่อง ของเดิมไม่เปลี่ยน `Search` ยังใช้ได้
>
> **เพิ่มเมื่อ 30 พ.ย. 2026** ต้อง restart backend ก่อนถึงจะเรียกได้ (ตัวเก่าตอบ 404)

---

## 1. ภาพรวม

| | |
|---|---|
| Method | `GET` |
| Auth | **ต้องใช้ token** (`proxy.ts` แนบให้อัตโนมัติเมื่อเรียกผ่าน `/api/backend`) |
| Backend (dev) | `http://localhost:5018/UserManagement/GetAllEmployee` |
| URL จาก Next.js | `/api/backend/UserManagement/GetAllEmployee` |
| ลำดับ | **คนที่สร้างล่าสุดก่อน** ตามระบบเดิม |

## 2. Query

ทุกตัวไม่บังคับ ชื่อ parameter ไม่สนตัวพิมพ์ **ส่งหลายตัวต้องตรงทุกตัว (AND)** ค่าว่างถือว่าไม่ได้ส่ง

| ชื่อ | ชนิด | ค่าเริ่มต้น | กฎ |
|---|---|---|---|
| `PageNumber` | int | `1` | ≥ 1 |
| `PageSize` | int | `20` | 1–100 |
| `UserName` | string | – | ส่วนหนึ่งของ username |
| `Firstname` | string | – | ส่วนหนึ่งของชื่อ **ไทยหรืออังกฤษ** (ไม่รวมคำนำหน้า) |
| `Lastname` | string | – | ส่วนหนึ่งของนามสกุล **ไทยหรืออังกฤษ** |
| `Search` | string | – | ช่องเดียวค้นรวม: ส่วนหนึ่งของ **username** หรือ **ชื่อเต็มไทย** (คำนำหน้า + ชื่อ + นามสกุล) ไม่สนตัวพิมพ์ ไม่สนช่องว่างในชื่อ พิมพ์ตามที่เห็นในตาราง เช่น `นายสมชาย ใจดี` ได้เลย |
| `IsEnable` | string | – | `T` = เปิดใช้งาน, `F` = ปิดใช้งาน, **ไม่ส่ง = ทั้งหมด** |
| `GroupId` | int | – | `id` จาก `GetEmployeeGroup` เฉพาะสมาชิกของกลุ่มนั้นโดยตรง ไม่รวมกลุ่มย่อย กลุ่มที่ไม่มี = ไม่พบข้อมูล |

ช่องข้อความทั้งหมดไม่สนตัวพิมพ์เล็ก/ใหญ่ ใช้ `Search` (ช่องเดียว) **หรือ** สามช่องแยกก็พอ ไม่ต้องส่งพร้อมกัน
ตารางไม่แสดงชื่ออังกฤษ จึงอาจเจอแถวที่ตรงเพราะชื่ออังกฤษ

**ตารางปัจจุบันแสดงเฉพาะคนที่เปิดใช้งาน ให้ส่ง `IsEnable=T`** ถ้าไม่ส่งจะมีคนที่ "ลบ" (ปิดใช้งาน) แล้วปนมา

ข้อมูล ณ 30 พ.ย. 2026: ทั้งหมด 562 คน เปิด 419 ปิด 143

## 3. Response

### 3.1 รูปแบบ

`PagedEnvelope` แบบเดียวกับ `SearchService` (`types/api.ts`)

```json
{
  "status": "success",
  "message": "พบข้อมูล 419 รายการ",
  "data": [
    {
      "id": "112DFCB5793647848B1AECFB865C9406",
      "userName": "nttest02",
      "salutationTh": "คุณ",
      "firstnameTh": "เจ้าหน้าที่",
      "lastnameTh": "ทดสอบ2",
      "position": "",
      "roleId": "1CE9D7882842E515C9292D42A3CC8E2F",
      "roleNameTh": "System Admin",
      "isEnable": "T",
      "groups": [
        { "id": "5", "refId": "45", "name": "การคลัง… - Agent.", "isEnable": "T" }
      ]
    }
  ],
  "meta": {
    "pagination": { "current_page": 1, "per_page": 20, "total": 419, "total_pages": 21 }
  }
}
```

- ไม่พบข้อมูล: 200 `data: []`, `message: "ไม่พบข้อมูล"`, `total: 0`, `total_pages: 0`
- ขอเลยหน้าสุดท้าย: 200 `data: []` แต่ `total` ยังเป็นจำนวนจริง (เช่น ลบคนสุดท้ายของหน้าสุดท้าย) ให้ถอยไปหน้า `total_pages`

### 3.2 Field

| Field | Type | ความหมาย |
|---|---|---|
| `id` | string | ใช้กับ `GetEmployeeById` / `UpdateEmployee` และเป็น `key` ของแถว ไม่ซ้ำ |
| `userName` | string | Username |
| `salutationTh`, `firstnameTh`, `lastnameTh` | string \| null | แยกส่วน ต่อชื่อด้วย `fullNameTh()` ที่มีอยู่ (บางคนไม่มีคำนำหน้า) |
| `position` | string \| null | อาจเป็น `""` |
| `roleId` | string | ใช้ในฟอร์มแก้ไข |
| `roleNameTh` | string \| null | ชื่อบทบาท **ไม่ต้องเรียก `GetRole` เพื่อแปลงแล้ว** |
| `isEnable` | string | `"T"` / `"F"` |
| `groups` | array | กลุ่มของคนนี้ เรียงตามชื่อ มีได้หลายกลุ่ม รวมกลุ่มที่ปิดแล้ว ไม่มี = `[]` แต่ละตัว `{ id, refId, name, isEnable }` |

ไม่มีวันเกิด, ข้อมูลติดต่อ ฯลฯ **กดแก้ไขค่อยเรียก [GetEmployeeById](GetEmployeeById.md) คนเดียว** เหมือนเดิม

### 3.3 Status code

| HTTP | เมื่อไร | Body |
|---|---|---|
| 200 | สำเร็จ (รวมกรณีไม่มีข้อมูล) | ข้อ 3.1 |
| 400 | `PageNumber` < 1, `PageSize` นอก 1–100, `IsEnable` ไม่ใช่ `T`/`F`, ค่าไม่ใช่ตัวเลข | ProblemDetails (`errors.PageNumber` / `errors.PageSize` / `errors.IsEnable` / `errors.GroupId`) |
| 401 | ไม่มี token, token หมดอายุ หรือ logout แล้ว | ว่าง |
| 403 | บทบาทไม่มีสิทธิ์หน้า `Employee` เมื่อเปิด `Permissions:Enforce` ([Permission.md](Permission.md)) | `{ "statusCode": 403, "message": "ไม่มีสิทธิ์ใช้งานส่วนนี้" }` |

---

## 4. ใช้ใน `mui-next-gcc`

### 4.1 Type และ client

```ts
// types/employee.ts
/** GET /UserManagement/GetAllEmployee (document/GetAllEmployee.md) */
export type EmployeeListItem = Pick<
  EmployeeResponse,
  'id' | 'userName' | 'salutationTh' | 'firstnameTh' | 'lastnameTh' | 'position' | 'roleId' | 'isEnable' | 'groups'
> & { roleNameTh: string | null };

// เพิ่มใน EmployeeResponse ด้วย: groups: EmployeeGroup[]
export interface EmployeeGroup {
  id: string;
  refId: string;
  name: string;
  isEnable: 'T' | 'F';
}
```

```ts
// lib/employee/client.ts
export async function getAllEmployees(
  opts: { page?: number; pageSize?: number; search?: string; isEnable?: 'T' | 'F'; signal?: AbortSignal } = {}
): Promise<PagedEnvelope<EmployeeListItem>> {
  const qs = new URLSearchParams({
    PageNumber: String(opts.page ?? 1),
    PageSize: String(opts.pageSize ?? 20)
  });
  if (opts.search?.trim()) qs.set('Search', opts.search.trim());
  if (opts.isEnable) qs.set('IsEnable', opts.isEnable);

  let res: Response;
  try {
    res = await fetch(`/api/backend/UserManagement/GetAllEmployee?${qs}`, {
      signal: opts.signal,
      cache: 'no-store'
    });
  } catch (e) {
    if ((e as Error).name === 'AbortError') throw e; // เปลี่ยนหน้า / พิมพ์ต่อ ไม่ใช่ error
    throw new EmployeeApiError(0, OFFLINE);
  }
  if (res.ok) return res.json();
  throw await toError(res, 'โหลดรายชื่อผู้ใช้งานไม่สำเร็จ');
}
```

(`request()` ที่มีอยู่แปลงทุก error เป็น `OFFLINE` รวมถึงการยกเลิก จึงเรียก `fetch` ตรง)

**ถ้าใช้ช่องค้นแยก** เพิ่ม `userName`, `firstname`, `lastname` ใน `opts` แล้ว:

```ts
for (const [key, value] of [
  ['UserName', opts.userName],
  ['Firstname', opts.firstname],
  ['Lastname', opts.lastname]
] as const) {
  if (value?.trim()) qs.set(key, value.trim());
}
```

### 4.2 สิ่งที่ต้องแก้ใน `EmployeeList.tsx`

| เดิม | เปลี่ยนเป็น |
|---|---|
| `useEmployees()` + `filterEmployees()` + `slice()` ฝั่งเว็บ | `getAllEmployees({ page, search, isEnable: 'T' })` ใช้ `data` เป็นแถว และ `meta.pagination` เป็นจำนวน/หน้า |
| `useEmployeeDetails()` (ยิง `GetEmployeeById` 20 ครั้งต่อหน้า) | **ลบทิ้ง** พร้อม `runLimited`, `DETAIL_CONCURRENCY`, แถบ "โหลดชื่อผู้ใช้…ไม่สำเร็จ" และปุ่มลองใหม่ของมัน |
| `roleCell(emp.roleId)` + `useLookup('GetRole')` | `row.roleNameTh` |
| `joinSalutation(e.nameTh)` | `fullNameTh(row)` ถ้าต้องการ "คุณ" ติดกับชื่อแบบเดิม ให้ครอบด้วย `joinSalutation(...)` |
| ค้นทันทีทุกตัวอักษร | หน่วง (debounce) ราว 300 ms, ยกเลิก request เก่าด้วย `AbortController`, และกลับไปหน้า 1 เมื่อคำค้นเปลี่ยน |
| `employees.reload()` หลังเพิ่ม/แก้/ลบ | โหลดหน้าปัจจุบันใหม่ **และ**ยังเรียก `employees.reload()` เพราะ drop-down เจ้าของเรื่องใช้ `GetEmployee` อยู่ |

ช่องค้นหาค้น username ได้แล้ว และดูคนที่ปิดใช้งานได้ด้วย `IsEnable=F` จึงตัดข้อ `employeeList` ใน `lib/data/api-pending.ts` ได้
เปิดใช้งานกลับทำผ่าน [UpdateEmployee](UpdateEmployee.md) ด้วย `isEnable: "T"`

`GetEmployee` **ยังอยู่เหมือนเดิม** สำหรับ drop-down ([GetEmployee.md](GetEmployee.md)) ไม่ต้องเปลี่ยนที่อื่น

---

## 5. ทดสอบ

```http
GET http://localhost:5018/UserManagement/GetAllEmployee?UserName=nttest&IsEnable=T&PageNumber=1&PageSize=20
Authorization: Bearer <token>
```
