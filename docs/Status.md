# จัดการสถานะ (`GetStatus` / `AddStatus` / `UpdateStatus` / `DeleteStatus`) สำหรับ Frontend

ใช้ทำเมนู **สถานะ** ในหน้าผู้ดูแลระบบ (`TblStatus`) รูปแบบเดียวกับ [Group.md](Group.md) (2 ชั้นผ่าน `refId`)
แต่มี 2 ชุดแยกกัน และมี `isType` ที่ระบบใช้ตัดสินว่าเรื่องเปิดหรือปิด

> อ้างอิงโค้ด: `Controllers/AdminController.cs`, `Dtos/AdminStatusResponse.cs`, `Dtos/CreateStatusRequest.cs`, `Dtos/UpdateStatusRequest.cs`
>
> **เพิ่มเมื่อ 30 พ.ย. 2026** ต้อง restart backend ก่อน (ตัวเก่าตอบ 404)

## 1. ภาพรวม

URL จาก Next.js ขึ้นต้นด้วย `/api/backend/Admin/` ทุกตัว**ต้องใช้ token** (`proxy.ts` แนบให้)

| ทำอะไร | Method และ path | สำเร็จ |
|---|---|---|
| ดู | `GET GetStatus` | 200 `AdminStatus[]` รวมที่ปิดแล้ว ทั้งสองชุด |
| เพิ่ม | `POST AddStatus` | 201 `AdminStatus` |
| แก้ไข / เปิดกลับ | `PUT UpdateStatus?id=` | 200 `AdminStatus` |
| ลบ (ปิดใช้งาน) | `DELETE DeleteStatus?id=` | 200 `AdminStatus` |

**drop-down สถานะใช้ `GET /ListOfValues/GetStatus` เหมือนเดิมทุกอย่าง** ([GetStatus.md](GetStatus.md)) ใช้ `/Admin/GetStatus`
เฉพาะหน้าจัดการ เพราะมีแถวที่ปิดแล้วปนอยู่

## 2. `AdminStatus`

```json
{
  "id": "332E6D76F258C8294B160C20642AB9F6",
  "refId": "67F7D634C1D74FDE512C164D6A2A1EF9",
  "statusType": "SERVICE",
  "nameTh": "Internally Closed",
  "nameEn": "Internally Closed",
  "isType": "CLOSE",
  "isDefault": "F",
  "isEnable": "T"
}
```

| Field | Type | ความหมาย |
|---|---|---|
| `id` | string | รหัสสถานะ |
| `refId` | string | สถานะหลัก `refId === id` = เป็นสถานะหลักเอง |
| `statusType` | `"SERVICE"` / `"ACTIVITY"` | ชุด: ของ**เรื่อง** / ของ**งาน** (การปฏิบัติงาน) |
| `nameTh` | string | ชื่อที่ใช้แสดงและอยู่ในรายงาน |
| `nameEn` | string \| null | ชื่ออังกฤษ (บางแถวในข้อมูลเดิมว่าง) |
| `isType` | `"OPEN"` / `"PENDING"` / `"CLOSE"` / `"CANCEL"` | ความหมาย `OPEN`/`PENDING` = ยังไม่ปิด, `CLOSE`/`CANCEL` = จบแล้ว |
| `isDefault` | `"T"` / `"F"` | ค่าเริ่มต้น **มีได้ตัวเดียวต่อกลุ่ม** (ข้อ 3.5) |
| `isEnable` | `"T"` / `"F"` | เปิด / ปิดใช้งาน |

## 3. แต่ละ API

### 3.1 `GET GetStatus?statusType=&isEnable=`

ไม่บังคับทั้งคู่: `statusType` = `SERVICE` / `ACTIVITY` (ไม่ส่ง = ทั้งสองชุด **ต่างจาก `ListOfValues/GetStatus`** ที่ไม่ส่ง = `SERVICE`),
`isEnable` = `T` / `F` (ไม่ส่ง = ทั้งหมด) ได้รายการเรียบ เรียงตามชุดแล้วตามชื่อ ไม่แบ่งหน้า (ตอนนี้ 17 แถว: เรื่อง 14 งาน 3)

### 3.2 `POST AddStatus`

```json
{ "refId": "67F7D634C1D74FDE512C164D6A2A1EF9", "statusType": "SERVICE", "nameTh": "ชื่อสถานะ", "nameEn": "Name", "isType": "CLOSE", "isDefault": "F" }
```

| Field | บังคับ | กฎ |
|---|---|---|
| `refId` | | ไม่ส่ง / `null` / `""` = **สถานะหลัก** ส่ง = **สถานะย่อย** ต้องเป็น id ของสถานะหลักที่เปิดใช้งาน**ในชุดเดียวกัน** (มีได้ 2 ชั้น) |
| `statusType` | ✔ | `SERVICE` / `ACTIVITY` ตัวพิมพ์ใหญ่ |
| `nameTh` | ✔ | ไม่ว่าง ไม่เกิน 200 ตัวอักษร ตัดช่องว่างหัวท้ายให้ ซ้ำได้ |
| `nameEn` | | ไม่เกิน 200 ตัวอักษร ไม่ส่ง / `null` / `""` = ใช้ชื่อไทย |
| `isType` | ✔ | `OPEN` / `PENDING` / `CLOSE` / `CANCEL` ตัวพิมพ์ใหญ่ **แก้ทีหลังไม่ได้** ไม่จำเป็นต้องตรงกับสถานะหลัก |
| `isDefault` | | `T` / `F` ไม่ส่ง = `F` |

`id` ระบบออกให้ แถวใหม่เปิดใช้งานทันที **สถานะหลักที่เพิ่มในชุด `SERVICE` จะขึ้นในฟอร์มเปิดเรื่องทันที** เพราะฟอร์มแสดงสถานะหลักทุกตัว

### 3.3 `PUT UpdateStatus?id=`

```json
{ "nameTh": "ชื่อใหม่", "nameEn": "New name", "isDefault": "F", "isEnable": "T" }
```

- **ต้องส่ง `nameTh`, `isDefault`, `isEnable` ทุกครั้ง** (ขาด = 400) `nameEn` ไม่ส่ง = **เปลี่ยนเป็นชื่อไทย**
- **แก้ `refId`, `statusType`, `isType` ไม่ได้** (ส่งมาก็ไม่มีผล ในฟอร์มให้แสดงอย่างเดียว) เพราะถ้าเปลี่ยน `isType` เรื่องทั้งหมดที่ใช้สถานะนั้น
  จะสลับเปิด/ปิดทันทีโดยวันที่ปิดไม่เปลี่ยนตาม ถ้าเพิ่มผิดให้ลบแล้วเพิ่มใหม่
- ใช้เปิดแถวที่ลบไปแล้วกลับด้วย `isEnable: "T"` สถานะย่อยเปิดได้เมื่อสถานะหลักเปิดอยู่ ไม่งั้น 409
- แก้ชื่อแล้วมีผลกับเรื่องเก่าและรายงานย้อนหลังทันที

### 3.4 `DELETE DeleteStatus?id=`

**ไม่ได้ลบแถวจริง** แค่ปิดใช้งาน ลบซ้ำได้ 200 เรื่อง/งานเดิมยังเก็บ id นี้ ยังแสดงชื่อ และเปิด/ปิดเหมือนเดิม
แค่เลือกใหม่จาก drop-down ไม่ได้ **ลบได้แม้มีเรื่องใช้อยู่** จึงควรถามยืนยันก่อน ลบไม่ได้ 2 กรณี (409):

- สถานะหลักที่ยังมีสถานะย่อยเปิดอยู่ ให้ลบสถานะย่อยก่อน (ระบบเดิมลบสถานะย่อยให้ด้วย ที่นี่ไม่ทำ กันลบเกินโดยไม่รู้ตัว)
- สถานะของงานประเภท `CLOSE` ตัวสุดท้ายที่เปิดอยู่ (ตอนนี้คือ "ปิด") เพราะการเปิดเรื่องใหม่ต้องใช้

**อย่าลบสถานะหลัก เปิดเรื่อง / ปิดเรื่อง / ยกเลิก ของชุด `SERVICE`** ฟอร์มเปิด/แก้เรื่องมีแค่ 3 ตัวนี้ ถ้าหายจะปิดหรือเปิดเรื่องไม่ได้
(API กันไว้แค่เมื่อยังมีสถานะย่อยเปิดอยู่ ซึ่งตอนนี้ทั้งสามตัวมี)

### 3.5 ค่าเริ่มต้น

มีได้ตัวเดียวต่อกลุ่ม กลุ่มคือ สถานะหลักของชุดเดียวกัน หรือสถานะย่อยของสถานะหลักเดียวกัน ส่ง `isDefault: "T"` แล้วตัวเดิม
**ในกลุ่มเดียวกัน**จะกลายเป็น `"F"` ให้เอง กลุ่มอื่นไม่เปลี่ยน **โหลดรายการใหม่หลังบันทึกทุกครั้ง**

มีผลจริงกับฟอร์มทันที: สถานะหลักชุด `SERVICE` = ค่าเริ่มต้นตอนเปิดเรื่อง (ตอนนี้ "เปิดเรื่อง"), ชุด `ACTIVITY` = ค่าเริ่มต้นตอนเพิ่มงาน (ตอนนี้ "ปิด")

## 4. Error

| HTTP | เมื่อไร | Body |
|---|---|---|
| 400 | ข้อมูลผิด: `errors.NameTh` / `errors.NameEn` / `errors.RefId` / `errors.StatusType` / `errors.IsType` / `errors.IsDefault` / `errors.IsEnable` / `errors.statusType`, `errors.isEnable` (`GetStatus`) / `errors.id` | ProblemDetails |
| 401 | ไม่มี token, หมดอายุ หรือ logout แล้ว | ว่าง |
| 403 | บทบาทไม่มีสิทธิ์หน้า `Status` เมื่อเปิด `Permissions:Enforce` ([Permission.md](Permission.md)) | `{ "statusCode": 403, "message": "ไม่มีสิทธิ์ใช้งานส่วนนี้" }` |
| 404 | ไม่มีสถานะนี้ | `{ statusCode, message: "ไม่พบข้อมูลสถานะ" }` |
| 409 | ลบ/ปิด/เปิดกลับไม่ได้ (ข้อ 3.3, 3.4) | `{ statusCode, message }` ภาษาไทย แสดงให้ผู้ใช้ได้เลย |

## 5. โค้ดตัวอย่าง

`call()` ตัวเดียวกับ [Gender.md](Gender.md) ข้อ 5

```ts
export type StatusIsType = 'OPEN' | 'PENDING' | 'CLOSE' | 'CANCEL';

export interface AdminStatus {
  id: string;
  refId: string;
  statusType: 'SERVICE' | 'ACTIVITY';
  nameTh: string;
  nameEn: string | null;
  isType: StatusIsType;
  isDefault: 'T' | 'F';
  isEnable: 'T' | 'F';
}

export const getAdminStatuses = () => call<AdminStatus[]>('GET', 'GetStatus');
export const addStatus = (b: {
  refId?: string | null;
  statusType: 'SERVICE' | 'ACTIVITY';
  nameTh: string;
  nameEn?: string | null;
  isType: StatusIsType;
  isDefault?: 'T' | 'F';
}) => call<AdminStatus>('POST', 'AddStatus', b);
export const updateStatus = (
  id: string,
  b: Pick<AdminStatus, 'nameTh' | 'nameEn' | 'isDefault' | 'isEnable'>
) => call<AdminStatus>('PUT', `UpdateStatus?id=${encodeURIComponent(id)}`, b);
export const deleteStatus = (id: string) =>
  call<AdminStatus>('DELETE', `DeleteStatus?id=${encodeURIComponent(id)}`);
```

หลังเพิ่ม/แก้/ลบ ให้เรียก `loadLookup('GetStatus?statusType=SERVICE', true)` หรือ `...=ACTIVITY` ตามชุดที่แก้ เพราะ drop-down สถานะ cache รายการไว้
