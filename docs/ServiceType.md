# จัดการประเภท (`GetServiceType` / `AddServiceType` / `UpdateServiceType` / `DeleteServiceType`) สำหรับ Frontend

ใช้ทำเมนู **ประเภท** ในหน้าผู้ดูแลระบบ (`TblCategory`) รูปแบบเดียวกับ [Status.md](Status.md) แต่มี 3 ชุดและเป็นต้นไม้หลายชั้น

> อ้างอิงโค้ด: `Controllers/AdminController.cs`, `Dtos/AdminServiceTypeResponse.cs`, `Dtos/CreateServiceTypeRequest.cs`, `Dtos/UpdateServiceTypeRequest.cs`
>
> **เพิ่มเมื่อ 30 พ.ย. 2026** ต้อง restart backend ก่อน (ตัวเก่าตอบ 404)

## 1. ภาพรวม

URL จาก Next.js ขึ้นต้นด้วย `/api/backend/Admin/` ทุกตัว**ต้องใช้ token** (`proxy.ts` แนบให้)

| ทำอะไร | Method และ path | สำเร็จ |
|---|---|---|
| ดู | `GET GetServiceType` | 200 `AdminServiceType[]` รวมที่ปิดแล้ว ทั้ง 3 ชุด |
| เพิ่ม | `POST AddServiceType` | 201 `AdminServiceType` |
| แก้ไข / เปิดกลับ | `PUT UpdateServiceType?id=` | 200 `AdminServiceType` |
| ลบ (ปิดใช้งาน) | `DELETE DeleteServiceType?id=` | 200 `AdminServiceType` |

**drop-down ใช้ `GET /ListOfValues/GetCategory` (ชื่อเดิม `GetServiceType` ยังเรียกได้ชั่วคราว) และ `GetContactType`** ใช้ `/Admin/GetServiceType`
เฉพาะหน้าจัดการ เพราะมีแถวที่ปิดแล้วปนอยู่

### 3 ชุด (`categoryType`)

| ชุด | คือ | ใช้ที่ | ความลึก | ตอนนี้ |
|---|---|---|---|---|
| `SERVICE` | ประเภทบริการ | ฟอร์มเปิดเรื่อง, ค้นหา, รายงาน 07 | ไม่จำกัด (ตอนนี้ 4 ชั้น) | 49 |
| `CONTACT` | ประเภทการรับสาย | หน้ารับสาย (`GetContactType`), รายงาน 05/06 | ไม่เกิน 3 ชั้น (กลุ่ม → radio → drop-down) | 22 |
| `ACTIVITY` | ประเภทงาน | ฟอร์มเพิ่มงาน | 1 ชั้น | 12 |

## 2. `AdminServiceType`

```json
{
  "id": "0168B738100C4CBAB9AA45906AD4D8E5",
  "refId": "0168B738100C4CBAB9AA45906AD4D8E5",
  "categoryType": "SERVICE",
  "nameTh": "Q&A",
  "nameEn": "Q&A",
  "remark": "สอบถาม",
  "isDefault": "T",
  "isEnable": "T"
}
```

| Field | Type | ความหมาย |
|---|---|---|
| `id` | string | รหัสประเภท |
| `refId` | string | ประเภทที่อยู่เหนือขึ้นไป `refId === id` = ประเภทหลัก |
| `categoryType` | `"SERVICE"` / `"CONTACT"` / `"ACTIVITY"` | ชุด |
| `nameTh`, `nameEn` | string, string \| null | ชื่อ |
| `remark` | string \| null | หมายเหตุจากระบบเดิม ชุด `ACTIVITY` ค่า `TRANSFER` คือประเภทที่ส่งต่องานได้ (Call -Transfer, Correspondence, Follow Up) API ยังไม่ใช้ค่านี้ |
| `isDefault` | `"T"` / `"F"` | ค่าเริ่มต้น ข้อมูลเดิมมีหลายตัวเป็น `"T"` พร้อมกัน (ดู 3.5) |
| `isEnable` | `"T"` / `"F"` | เปิด / ปิดใช้งาน |

## 3. แต่ละ API

### 3.1 `GET GetServiceType?categoryType=&isEnable=`

ไม่บังคับทั้งคู่: `categoryType` ไม่ส่ง = ทุกชุด, `isEnable` = `T` / `F` ไม่ส่ง = ทั้งหมด
ได้รายการเรียบ เรียงตามชุดแล้วตามชื่อไทย ไม่แบ่งหน้า (ตอนนี้ 83 แถว) ต่อเป็นต้นไม้เองด้วย `refId` แบบ `serviceTypeRows()`

### 3.2 `POST AddServiceType`

```json
{ "refId": "BFAED56ADC044D11A166A7B41F920519", "categoryType": "SERVICE", "nameTh": "ชื่อประเภท", "nameEn": "Name", "remark": null, "isDefault": "F" }
```

| Field | บังคับ | กฎ |
|---|---|---|
| `refId` | | ไม่ส่ง / `null` / `""` = **ประเภทหลัก** ส่ง = อยู่ใต้ประเภทนั้น ซึ่งต้องเปิดใช้งาน **อยู่ชุดเดียวกัน** และไม่ลึกเกินตารางข้อ 1 |
| `categoryType` | ✔ | `SERVICE` / `CONTACT` / `ACTIVITY` ตัวพิมพ์ใหญ่ **แก้ทีหลังไม่ได้** |
| `nameTh` | ✔ | ไม่ว่าง ไม่เกิน 200 ตัวอักษร ตัดช่องว่างหัวท้ายให้ ซ้ำได้ |
| `nameEn` | | ไม่เกิน 200 ตัวอักษร ไม่ส่ง / `null` / `""` = ใช้ชื่อไทย |
| `remark` | | ไม่เกิน 255 ตัวอักษร |
| `isDefault` | | `T` / `F` ไม่ส่ง = `F` |

`id` ระบบออกให้ แถวใหม่เปิดใช้งานทันที

**เตือนผู้ใช้ก่อนเพิ่มใต้ประเภทที่ยังไม่มีประเภทย่อย:** ตัวแม่จะกลายเป็นหัวกลุ่ม **เลือกไม่ได้อีก** ทั้งในฟอร์มเปิดเรื่อง (`serviceTypeRows`)
และหน้ารับสาย (API ตอบ 400 ถ้าส่งตัวแม่) เช่น เพิ่มใต้ Q&A ซึ่งมี 50,364 เรื่อง แก้กลับได้โดยลบประเภทย่อยทั้งหมด

### 3.3 `PUT UpdateServiceType?id=`

```json
{ "nameTh": "ชื่อใหม่", "nameEn": "New name", "remark": null, "isDefault": "F", "isEnable": "T" }
```

- **ต้องส่ง `nameTh`, `isDefault`, `isEnable` ทุกครั้ง** (ขาด = 400) `nameEn` ไม่ส่ง = **เปลี่ยนเป็นชื่อไทย**
- `remark` ไม่ส่ง / `null` = **คงเดิม**, `""` = ล้าง
- **แก้ `refId` และ `categoryType` ไม่ได้** (ส่งมาก็ไม่มีผล) ถ้าเพิ่มผิดที่ให้ลบแล้วเพิ่มใหม่
- เปิดแถวที่ลบไปแล้วกลับด้วย `isEnable: "T"` ได้เมื่อประเภทที่อยู่เหนือขึ้นไปเปิดอยู่ ไม่งั้น 409
- แก้ชื่อแล้วมีผลกับข้อมูลเก่าและรายงานย้อนหลังทันที **ดูข้อ 4 ก่อนแก้ชื่อ**

### 3.4 `DELETE DeleteServiceType?id=`

**ไม่ได้ลบแถวจริง** แค่ปิดใช้งาน ลบซ้ำได้ 200 ข้อมูลเดิมยังเก็บ id และแสดงชื่อ **ลบได้แม้มีข้อมูลใช้อยู่** จึงควรถามยืนยันก่อน
**รายงานย้อนหลังไม่เปลี่ยน** แต่ประเภทที่ปิดหายจากตัวเลือกของรายงาน 07 ([report-master-data-disable.md](report-master-data-disable.md))

| ชุด | ผลของการลบ |
|---|---|
| `SERVICE` | เลือกใหม่ไม่ได้ เรื่องเดิมบันทึกซ้ำได้ |
| `CONTACT` | เลือกใหม่ไม่ได้ `AddNewContact` ด้วยประเภทนี้ได้ 400 (หน้ารับสายที่เปิดค้างให้โหลดรายการใหม่) |
| `ACTIVITY` | เลือกใหม่ไม่ได้ และ**แก้งานเดิมที่ใช้ประเภทนี้ไม่ได้** (`UpdateServiceOperations` ตอบ 400 ถ้าส่ง `categoryId` เดิม) จนกว่าจะเปลี่ยนประเภท |

ลบไม่ได้ 2 กรณี (409): ยังมีประเภทย่อยเปิดอยู่ (ระบบเดิมลบให้ทั้งกิ่ง ที่นี่ไม่ทำ) และ **Call - Inbound** เพราะระบบใช้กับงานแรกของทุกเรื่อง

### 3.5 ค่าเริ่มต้น

**มีผลเฉพาะชุด `ACTIVITY`:** ใช้ตอน `AddNewServiceOperations` ไม่ส่ง `categoryId` (ตอนนี้ยังไม่มีตัวไหนเป็น `"T"`) ชุดอื่นไม่มีที่ใช้
เปลี่ยนจาก `"F"` เป็น `"T"` แล้วตัวอื่นที่อยู่ใต้ประเภทเดียวกัน (หรือประเภทหลักในชุดเดียวกัน) จะกลายเป็น `"F"`
ส่ง `"T"` ซ้ำในแถวที่เป็น `"T"` อยู่แล้ว ไม่กระทบแถวอื่น **โหลดรายการใหม่หลังบันทึกทุกครั้ง**

## 4. ชื่อและ id ที่ระบบอ้างตรง ๆ

เปลี่ยนชื่อแถวเหล่านี้แล้วระบบจะทำงานผิดโดยไม่มี error ควรเตือนผู้ใช้

| แถว | ใครอ้าง | ถ้าเปลี่ยนชื่อ |
|---|---|---|
| `CONTACT`: Non Service | `isNonServiceGroup()` ของ frontend (ชื่อ) | หน้ารับสายไม่รู้ว่าเป็นกลุ่ม Non Service |
| `CONTACT` ใต้ Out of Scope: ระบายความเครียด…สังคม / เศรษฐกิจ / การเมือง / กฎหมาย / ทรัพยากร | รายงาน 05/06 (คำในชื่อ) | ตัวเลขช่องนั้นหายจากรายงาน รวมย้อนหลัง |
| `ACTIVITY`: Call -Transfer, Correspondence, Follow Up | `isTransferActivity()` ของ frontend (ชื่อ) | ส่งต่องานให้กลุ่ม/ผู้รับไม่ได้ |

รายงาน 05/06 อ้าง id ของ `CONTACT` เดิมเกือบทุกแถว **ประเภทการรับสายที่เพิ่มใหม่จะไม่มีช่องของตัวเองในรายงาน** (อาจนับในยอดรวม)

## 5. Error

| HTTP | เมื่อไร | Body |
|---|---|---|
| 400 | ข้อมูลผิด: `errors.NameTh` / `errors.NameEn` / `errors.RefId` (รวมลึกเกิน) / `errors.CategoryType` / `errors.Remark` / `errors.IsDefault` / `errors.IsEnable` / `errors.categoryType`, `errors.isEnable` (`GetServiceType`) / `errors.id` | ProblemDetails |
| 401 | ไม่มี token, หมดอายุ หรือ logout แล้ว | ว่าง |
| 403 | บทบาทไม่มีสิทธิ์หน้า `Category` (`GetServiceType` ใช้สิทธิ์ `Report` แทนได้) เมื่อเปิด `Permissions:Enforce` ([Permission.md](Permission.md)) | `{ "statusCode": 403, "message": "ไม่มีสิทธิ์ใช้งานส่วนนี้" }` |
| 404 | ไม่มีประเภทนี้ | `{ statusCode, message: "ไม่พบข้อมูลประเภท" }` |
| 409 | ลบ/ปิด/เปิดกลับไม่ได้ (ข้อ 3.3, 3.4) | `{ statusCode, message }` ภาษาไทย แสดงให้ผู้ใช้ได้เลย |

## 6. โค้ดตัวอย่าง

`call()` ตัวเดียวกับ [Gender.md](Gender.md) ข้อ 5

```ts
export type CategoryType = 'SERVICE' | 'CONTACT' | 'ACTIVITY';

export interface AdminServiceType {
  id: string;
  refId: string;
  categoryType: CategoryType;
  nameTh: string;
  nameEn: string | null;
  remark: string | null;
  isDefault: 'T' | 'F';
  isEnable: 'T' | 'F';
}

type ServiceTypeBody = { nameTh: string; nameEn?: string | null; remark?: string | null; isDefault: 'T' | 'F' };

export const getAdminServiceTypes = (categoryType?: CategoryType) =>
  call<AdminServiceType[]>('GET', `GetServiceType${categoryType ? `?categoryType=${categoryType}` : ''}`);
export const addServiceType = (b: ServiceTypeBody & { refId?: string | null; categoryType: CategoryType }) =>
  call<AdminServiceType>('POST', 'AddServiceType', b);
export const updateServiceType = (id: string, b: ServiceTypeBody & { isEnable: 'T' | 'F' }) =>
  call<AdminServiceType>('PUT', `UpdateServiceType?id=${encodeURIComponent(id)}`, b);
export const deleteServiceType = (id: string) =>
  call<AdminServiceType>('DELETE', `DeleteServiceType?id=${encodeURIComponent(id)}`);
```

หลังเพิ่ม/แก้/ลบ ให้เรียก `loadLookup('GetCategory', true)` และถ้าเป็นชุด `CONTACT` เรียก `loadLookup('GetContactType', true)` ด้วย
