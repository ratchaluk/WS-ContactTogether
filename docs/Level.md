# จัดการระดับ (`GetLevel` / `AddLevel` / `UpdateLevel` / `DeleteLevel`) สำหรับ Frontend

ใช้ทำเมนู **ระดับ** ในหน้าผู้ดูแลระบบ (`TblLevel`) รูปแบบเดียวกับ [Channel.md](Channel.md) แต่แบ่งเป็น 3 ประเภท และมีลำดับ (`multiplier`)

> อ้างอิงโค้ด: `Controllers/AdminController.cs`, `Dtos/AdminLevelResponse.cs`, `Dtos/CreateLevelRequest.cs`, `Dtos/UpdateLevelRequest.cs`
>
> **เพิ่มเมื่อ 30 พ.ย. 2026** ต้อง restart backend ก่อน (ตัวเก่าตอบ 404)

## 1. ภาพรวม

URL จาก Next.js ขึ้นต้นด้วย `/api/backend/Admin/` ทุกตัว**ต้องใช้ token** (`proxy.ts` แนบให้)

| ทำอะไร | Method และ path | สำเร็จ |
|---|---|---|
| ดู | `GET GetLevel` | 200 `AdminLevel[]` รวมที่ปิดแล้ว ทุกประเภท |
| เพิ่ม | `POST AddLevel` | 201 `AdminLevel` |
| แก้ไข / เปิดกลับ | `PUT UpdateLevel?id=` | 200 `AdminLevel` |
| ลบ (ปิดใช้งาน) | `DELETE DeleteLevel?id=` | 200 `AdminLevel` |

**drop-down ระดับใช้ `GET /ListOfValues/GetLevel?levelType=` เหมือนเดิมทุกอย่าง** ([GetLevel.md](GetLevel.md)) ใช้ `/Admin/GetLevel`
เฉพาะหน้าจัดการ เพราะมีแถวที่ปิดแล้วปนอยู่

## 2. `AdminLevel`

```json
{
  "id": "2B38BAE2A423C58915F7F2FA41982A50",
  "levelType": "SEVERITY",
  "nameTh": "ปกติ",
  "nameEn": "Normal",
  "multiplier": 1,
  "isDefault": "T",
  "isEnable": "T"
}
```

| Field | Type | ความหมาย |
|---|---|---|
| `id` | string | รหัสระดับ |
| `levelType` | `"SEVERITY"` / `"PRIORITY"` / `"SECRET"` | ความเร่งด่วน / ความสำคัญ / ชั้นความลับ |
| `nameTh` | string | ชื่อที่ใช้แสดง |
| `nameEn` | string \| null | ชื่ออังกฤษ |
| `multiplier` | number \| null | ลำดับภายในประเภท รายการเรียงตามค่านี้ (น้อยไปมาก) `SEVERITY`/`SECRET` 1 = ต่ำสุด แต่ `PRIORITY` 1 = **เร่งที่สุด** |
| `isDefault` | `"T"` / `"F"` | ค่าเริ่มต้น **มีได้ตัวเดียวต่อประเภท** |
| `isEnable` | `"T"` / `"F"` | เปิด / ปิดใช้งาน |

## 3. แต่ละ API

### 3.1 `GET GetLevel?levelType=&isEnable=`

ไม่บังคับทั้งคู่: `levelType` ไม่ส่ง = ทุกประเภท (**ต่างจาก `ListOfValues/GetLevel`** ที่บังคับ), `isEnable` = `T` / `F` ไม่ส่ง = ทั้งหมด
เรียงตามประเภท, `multiplier`, ชื่อไทย ไม่แบ่งหน้า (ตอนนี้ 16 แถว เปิด 12 ปิด 4 ซึ่งเป็น `PRIORITY` ชุดเก่า)

### 3.2 `POST AddLevel`

```json
{ "levelType": "SEVERITY", "nameTh": "วิกฤต", "nameEn": "Critical", "multiplier": 5, "isDefault": "F" }
```

| Field | บังคับ | กฎ |
|---|---|---|
| `levelType` | ✔ | `SEVERITY` / `PRIORITY` / `SECRET` ตัวพิมพ์ใหญ่ **แก้ทีหลังไม่ได้** |
| `nameTh` | ✔ | ไม่ว่าง ไม่เกิน 200 ตัวอักษร ตัดช่องว่างหัวท้ายให้ ซ้ำได้ |
| `nameEn` | | ไม่เกิน 200 ตัวอักษร ไม่ส่ง / `null` / `""` = ใช้ชื่อไทย |
| `multiplier` | ✔ | ตัวเลข 0–999 มีทศนิยมได้ ซ้ำได้ (ซ้ำ = เรียงต่อด้วยชื่อ) |
| `isDefault` | | `T` / `F` ไม่ส่ง = `F` |

`id` ระบบออกให้ แถวใหม่เปิดใช้งานทันที และขึ้นใน drop-down ของประเภทนั้น

### 3.3 `PUT UpdateLevel?id=`

```json
{ "nameTh": "วิกฤต", "nameEn": "Critical", "multiplier": 5, "isDefault": "F", "isEnable": "T" }
```

- **ต้องส่ง `nameTh`, `multiplier`, `isDefault`, `isEnable` ทุกครั้ง** (ขาด = 400) `nameEn` ไม่ส่ง = **เปลี่ยนเป็นชื่อไทย**
- **แก้ `levelType` ไม่ได้** (ส่งมาก็ไม่มีผล) เพราะเรื่องที่ใช้อยู่จะมี id ผิดประเภท ถ้าเพิ่มผิดให้ลบแล้วเพิ่มใหม่
- ใช้เปิดแถวที่ลบไปแล้วกลับด้วย `isEnable: "T"`
- แก้ชื่อแล้วมีผลกับเรื่องเก่าที่ใช้ระดับนี้ทันที

### 3.4 `DELETE DeleteLevel?id=`

**ไม่ได้ลบแถวจริง** แค่ปิดใช้งานเหมือนระบบเดิม ลบซ้ำได้ 200 **ลบได้แม้มีเรื่องใช้อยู่** จึงควรถามยืนยันก่อน
เรื่องและบทบาทเดิมยังเก็บ id นี้ ยังแสดงชื่อ และบันทึกซ้ำได้ แค่เลือกใหม่จาก drop-down ไม่ได้
ระดับ `SECRET` ใช้กับบทบาท (`levelSecretId` ของ `GetRole`) ด้วย ไม่ใช่แค่เรื่อง

### 3.5 ค่าเริ่มต้น

ส่ง `isDefault: "T"` แล้วตัวเดิม**ของประเภทเดียวกัน**จะกลายเป็น `"F"` ให้เอง ประเภทอื่นไม่เปลี่ยน **โหลดรายการใหม่หลังบันทึกทุกครั้ง**

**มีผลกับเรื่องใหม่ทันที** หน้าเปิดเรื่องส่งค่าเริ่มต้นของ `SEVERITY` และ `SECRET` ให้เองโดยไม่แสดงให้เลือก (`services/new/page.tsx`)
ถ้าลบตัวที่เป็นค่าเริ่มต้นโดยไม่ตั้งตัวอื่น เรื่องใหม่จะไม่มีระดับนั้น

## 4. Error

| HTTP | เมื่อไร | Body |
|---|---|---|
| 400 | ข้อมูลผิด: `errors.NameTh` / `errors.NameEn` / `errors.LevelType` / `errors.Multiplier` / `errors.IsDefault` / `errors.IsEnable` / `errors.levelType`, `errors.isEnable` (`GetLevel`) / `errors.id` ค่าที่ไม่ใช่ตัวเลขได้ `errors["$.multiplier"]` | ProblemDetails |
| 401 | ไม่มี token, หมดอายุ หรือ logout แล้ว | ว่าง |
| 403 | บทบาทไม่มีสิทธิ์หน้า `Level` เมื่อเปิด `Permissions:Enforce` ([Permission.md](Permission.md)) | `{ "statusCode": 403, "message": "ไม่มีสิทธิ์ใช้งานส่วนนี้" }` |
| 404 | ไม่มีระดับนี้ | `{ statusCode, message: "ไม่พบข้อมูลระดับ" }` แสดงให้ผู้ใช้ได้เลย |

## 5. โค้ดตัวอย่าง

`call()` ตัวเดียวกับ [Gender.md](Gender.md) ข้อ 5

```ts
export interface AdminLevel {
  id: string;
  levelType: LevelType; // types/lookup.ts
  nameTh: string;
  nameEn: string | null;
  multiplier: number | null;
  isDefault: 'T' | 'F';
  isEnable: 'T' | 'F';
}

type LevelBody = { nameTh: string; nameEn?: string | null; multiplier: number; isDefault: 'T' | 'F' };

export const getAdminLevels = () => call<AdminLevel[]>('GET', 'GetLevel');
export const addLevel = (b: LevelBody & { levelType: LevelType }) => call<AdminLevel>('POST', 'AddLevel', b);
export const updateLevel = (id: string, b: LevelBody & { isEnable: 'T' | 'F' }) =>
  call<AdminLevel>('PUT', `UpdateLevel?id=${encodeURIComponent(id)}`, b);
export const deleteLevel = (id: string) =>
  call<AdminLevel>('DELETE', `DeleteLevel?id=${encodeURIComponent(id)}`);
```

หลังเพิ่ม/แก้/ลบ ให้เรียก ``loadLookup(`GetLevel?levelType=${levelType}`, true)`` ของประเภทที่แก้ เพราะ drop-down ระดับ cache รายการไว้
