# จัดการเพศ (`GetGender` / `AddGender` / `UpdateGender` / `DeleteGender`) สำหรับ Frontend

ใช้ทำเมนู **เพศ** ในหน้าผู้ดูแลระบบ (`TblGender`) รูปแบบเดียวกับ [Group.md](Group.md)

> อ้างอิงโค้ด: `Controllers/AdminController.cs`, `Dtos/AdminGenderResponse.cs`, `Dtos/CreateGenderRequest.cs`, `Dtos/UpdateGenderRequest.cs`
>
> **เพิ่มเมื่อ 30 พ.ย. 2026** ต้อง restart backend ก่อน (ตัวเก่าตอบ 404)
>
> **ย้ายจาก `/ListOfValues/` มาที่ `/Admin/` วันเดียวกัน** ฉบับก่อนหน้าของเอกสารนี้ใช้ path เก่าและ `isEnable=ALL` ให้ใช้ตามฉบับนี้

## 1. ภาพรวม

URL จาก Next.js ขึ้นต้นด้วย `/api/backend/Admin/` ทุกตัว**ต้องใช้ token** (`proxy.ts` แนบให้)

| ทำอะไร | Method และ path | สำเร็จ |
|---|---|---|
| ดู | `GET GetGender` | 200 `AdminGender[]` รวมที่ปิดแล้ว |
| เพิ่ม | `POST AddGender` | 201 `AdminGender` |
| แก้ไข / เปิดกลับ | `PUT UpdateGender?id=` | 200 `AdminGender` |
| ลบ (ปิดใช้งาน) | `DELETE DeleteGender?id=` | 200 `AdminGender` |

**drop-down เพศในฟอร์มใช้ `GET /ListOfValues/GetGender` เหมือนเดิมทุกอย่าง** (เฉพาะที่เปิดใช้งาน `{ id, nameTh, nameEn, isDefault }`)
ใช้ `/Admin/GetGender` เฉพาะหน้าจัดการ เพราะมีแถวที่ปิดแล้วปนอยู่

## 2. `AdminGender`

```json
{ "id": "C833A9E6D354B2AC350A50CFB41852A8", "nameTh": "ชาย", "nameEn": "Male", "isDefault": "F", "isEnable": "T" }
```

| Field | Type | ความหมาย |
|---|---|---|
| `id` | string | ส่งเป็น `genderId` ของพนักงาน/ผู้ติดต่อ |
| `nameTh` | string | ชื่อไทย |
| `nameEn` | string \| null | ชื่ออังกฤษ |
| `isDefault` | `"T"` / `"F"` | ตัวที่ drop-down เลือกให้ก่อน **มีได้ตัวเดียว** ตอนนี้คือ `--ไม่ระบุ--` |
| `isEnable` | `"T"` / `"F"` | เปิด / ปิดใช้งาน |

## 3. แต่ละ API

### 3.1 `GET GetGender?isEnable=`

ไม่บังคับ: `T` = เปิด, `F` = ปิด, ไม่ส่ง = ทั้งหมด เรียงตามชื่อไทย ไม่แบ่งหน้า (ตอนนี้ 3 แถว)

### 3.2 `POST AddGender`

```json
{ "nameTh": "อื่น ๆ", "nameEn": "Other", "isDefault": "F" }
```

| Field | บังคับ | กฎ |
|---|---|---|
| `nameTh` | ✔ | ไม่ว่าง ไม่เกิน 200 ตัวอักษร ตัดช่องว่างหัวท้ายให้ ซ้ำได้ |
| `nameEn` | | ไม่เกิน 200 ตัวอักษร ไม่ส่ง / `null` / `""` = ใช้ชื่อไทย |
| `isDefault` | | `T` / `F` ไม่ส่ง = `F` |

`id` ระบบออกให้ แถวใหม่เปิดใช้งานทันที

### 3.3 `PUT UpdateGender?id=`

```json
{ "nameTh": "อื่น ๆ", "nameEn": "Other", "isDefault": "F", "isEnable": "T" }
```

**ต้องส่ง `nameTh`, `isDefault`, `isEnable` ทุกครั้ง** (ขาด = 400) ส่วน `nameEn` ไม่ส่ง = **เปลี่ยนเป็นชื่อไทย** ฟอร์มจึงควรส่งค่าเดิมกลับมาด้วย
ใช้เปิดแถวที่ลบไปแล้วกลับด้วย `isEnable: "T"` แก้ชื่อแล้วมีผลกับข้อมูลเก่าที่ใช้เพศนี้ทันที รวมทั้งในรายงาน

### 3.4 `DELETE DeleteGender?id=`

**ไม่ได้ลบแถวจริง** แค่ปิดใช้งานเหมือนระบบเดิม ลบซ้ำได้ 200 **ลบได้แม้มีคนใช้อยู่** จึงควรถามยืนยันก่อน ผลคือ:

- ไม่ขึ้นใน drop-down อีก
- พนักงาน/ผู้ติดต่อเดิมยังเก็บ `genderId` นี้ และบันทึกซ้ำได้ ผลค้นหาผู้ติดต่อและรายงานยังแสดงชื่อ
- หน้าที่แปลงชื่อเองจาก `ListOfValues/GetGender` (เช่น `/profile`) จะหาไม่เจอและแสดง "-"
- ลบตัวที่เป็นค่าเริ่มต้น = ไม่มีตัวไหนถูกเลือกให้ก่อน จนกว่าจะตั้งตัวอื่น

### 3.5 ค่าเริ่มต้น

ส่ง `isDefault: "T"` (เพิ่มหรือแก้) ตัวเดิมจะกลายเป็น `"F"` ให้เอง ไม่ต้องยิงแก้สองครั้ง **โหลดรายการใหม่หลังบันทึกทุกครั้ง** เพราะแถวอื่นเปลี่ยนด้วย

## 4. Error

| HTTP | เมื่อไร | Body |
|---|---|---|
| 400 | ข้อมูลผิด: `errors.NameTh` / `errors.NameEn` / `errors.IsDefault` / `errors.IsEnable` / `errors.isEnable` (`GetGender`) / `errors.id` | ProblemDetails |
| 401 | ไม่มี token, หมดอายุ หรือ logout แล้ว | ว่าง |
| 403 | บทบาทไม่มีสิทธิ์หน้า `Gender` เมื่อเปิด `Permissions:Enforce` ([Permission.md](Permission.md)) | `{ "statusCode": 403, "message": "ไม่มีสิทธิ์ใช้งานส่วนนี้" }` |
| 404 | ไม่มีเพศนี้ | `{ statusCode, message: "ไม่พบข้อมูลเพศ" }` แสดงให้ผู้ใช้ได้เลย |

## 5. โค้ดตัวอย่าง

```ts
// GenderItem ใน types/lookup.ts (drop-down) ไม่ต้องแก้
export interface AdminGender {
  id: string;
  nameTh: string;
  nameEn: string | null;
  isDefault: 'T' | 'F';
  isEnable: 'T' | 'F';
}

async function call<T>(method: string, path: string, body?: unknown): Promise<T> {
  const res = await fetch(`/api/backend/Admin/${path}`, {
    method,
    cache: 'no-store',
    headers: body ? { 'Content-Type': 'application/json' } : undefined,
    body: body ? JSON.stringify(body) : undefined
  });
  if (res.ok) return res.json();
  const err = await res.json().catch(() => null);
  throw new Error(err?.message ?? 'ทำรายการไม่สำเร็จ'); // 404 มี message ไทย, 400 ดู err.errors
}

type GenderBody = { nameTh: string; nameEn?: string | null; isDefault: 'T' | 'F' };

export const getGenders = () => call<AdminGender[]>('GET', 'GetGender');
export const addGender = (b: GenderBody) => call<AdminGender>('POST', 'AddGender', b);
export const updateGender = (id: string, b: GenderBody & { isEnable: 'T' | 'F' }) =>
  call<AdminGender>('PUT', `UpdateGender?id=${encodeURIComponent(id)}`, b);
export const deleteGender = (id: string) =>
  call<AdminGender>('DELETE', `DeleteGender?id=${encodeURIComponent(id)}`);
```

หลังเพิ่ม/แก้/ลบ ให้เรียก `loadLookup('GetGender', true)` ด้วย เพราะ drop-down เพศ cache รายการไว้
ฟอร์มผู้ติดต่อที่ยังใช้ `EMPLOYEE_GENDER_OPTIONS` (hard-code) จะไม่เห็นเพศที่เพิ่มใหม่ ควรย้ายมาใช้ `useLookup('GetGender')`
