# จัดการช่องทางติดต่อ (`GetChannel` / `AddChannel` / `UpdateChannel` / `DeleteChannel`) สำหรับ Frontend

ใช้ทำเมนู **ช่องทางติดต่อ** ในหน้าผู้ดูแลระบบ (`TblChannel`) รูปแบบเดียวกับ [Gender.md](Gender.md) เพิ่มแค่ `remark`

> อ้างอิงโค้ด: `Controllers/AdminController.cs`, `Dtos/AdminChannelResponse.cs`, `Dtos/CreateChannelRequest.cs`, `Dtos/UpdateChannelRequest.cs`
>
> **เพิ่มเมื่อ 30 พ.ย. 2026** ต้อง restart backend ก่อน (ตัวเก่าตอบ 404)

## 1. ภาพรวม

URL จาก Next.js ขึ้นต้นด้วย `/api/backend/Admin/` ทุกตัว**ต้องใช้ token** (`proxy.ts` แนบให้)

| ทำอะไร | Method และ path | สำเร็จ |
|---|---|---|
| ดู | `GET GetChannel` | 200 `AdminChannel[]` รวมที่ปิดแล้ว |
| เพิ่ม | `POST AddChannel` | 201 `AdminChannel` |
| แก้ไข / เปิดกลับ | `PUT UpdateChannel?id=` | 200 `AdminChannel` |
| ลบ (ปิดใช้งาน) | `DELETE DeleteChannel?id=` | 200 `AdminChannel` |

**drop-down ช่องทางใช้ `GET /ListOfValues/GetChannel` เหมือนเดิมทุกอย่าง** ([GetChannel.md](GetChannel.md) เฉพาะที่เปิดใช้งาน `{ id, nameTh }`)
ใช้ `/Admin/GetChannel` เฉพาะหน้าจัดการ เพราะมีแถวที่ปิดแล้วปนอยู่

## 2. `AdminChannel`

```json
{
  "id": "332E6D76F258C8294B160C20642AB9F7",
  "nameTh": "Fax",
  "nameEn": "แฟกซ์",
  "isDefault": "F",
  "isEnable": "T",
  "remark": "^0[0-9]{8}$"
}
```

| Field | Type | ความหมาย |
|---|---|---|
| `id` | string | ส่งเป็น `channelId` / `channelIncomingId` / `channelOutgoingId` |
| `nameTh` | string | ชื่อที่ใช้แสดงทุกหน้าและในรายงาน |
| `nameEn` | string \| null | ชื่ออังกฤษ (บางแถวในข้อมูลเดิมสลับกับชื่อไทย หรือเป็น `""`) |
| `isDefault` | `"T"` / `"F"` | ค่าเริ่มต้น **มีได้ตัวเดียว** ตอนนี้คือ Phone (ดูข้อ 4) |
| `isEnable` | `"T"` / `"F"` | เปิด / ปิดใช้งาน |
| `remark` | string \| null | regular expression ที่ระบบเดิมใช้ตรวจข้อมูลติดต่อในหน้ารับสาย ว่าง = ไม่ตรวจ **API ใหม่ยังไม่ใช้ค่านี้ตรวจ** |

## 3. แต่ละ API

### 3.1 `GET GetChannel?isEnable=`

ไม่บังคับ: `T` = เปิด, `F` = ปิด, ไม่ส่ง = ทั้งหมด เรียงตามชื่อไทย ไม่แบ่งหน้า (ตอนนี้ 14 แถว)

### 3.2 `POST AddChannel`

```json
{ "nameTh": "Tiktok", "nameEn": "Tiktok", "isDefault": "F", "remark": "" }
```

| Field | บังคับ | กฎ |
|---|---|---|
| `nameTh` | ✔ | ไม่ว่าง ไม่เกิน 200 ตัวอักษร ตัดช่องว่างหัวท้ายให้ ซ้ำได้ |
| `nameEn` | | ไม่เกิน 200 ตัวอักษร ไม่ส่ง / `null` / `""` = ใช้ชื่อไทย |
| `isDefault` | | `T` / `F` ไม่ส่ง = `F` |
| `remark` | | ไม่เกิน 255 ตัวอักษร ไม่ส่ง = ไม่ตรวจ **API ไม่เช็กว่าเป็น regex ที่ถูกต้อง** |

`id` ระบบออกให้ แถวใหม่เปิดใช้งานทันที และขึ้นใน drop-down ช่องทาง

### 3.3 `PUT UpdateChannel?id=`

```json
{ "nameTh": "Tiktok", "nameEn": "Tiktok", "isDefault": "F", "isEnable": "T", "remark": "" }
```

- **ต้องส่ง `nameTh`, `isDefault`, `isEnable` ทุกครั้ง** (ขาด = 400)
- `nameEn` ไม่ส่ง = **เปลี่ยนเป็นชื่อไทย** ฟอร์มจึงควรส่งค่าเดิมกลับมาด้วย
- `remark` ไม่ส่ง / `null` = **คงเดิม**, `""` = ล้าง ฟอร์มที่ไม่มีช่องนี้จึงไม่ทำให้ค่าหาย
- ใช้เปิดแถวที่ลบไปแล้วกลับด้วย `isEnable: "T"`
- แก้ชื่อแล้วมีผลกับเรื่องเก่าและรายงานย้อนหลังทันที เพราะเก็บแค่ id

### 3.4 `DELETE DeleteChannel?id=`

**ไม่ได้ลบแถวจริง** แค่ปิดใช้งานเหมือนระบบเดิม ลบซ้ำได้ 200 **ลบได้แม้มีเรื่องใช้อยู่** จึงควรถามยืนยันก่อน ผลคือ:

- ไม่ขึ้นใน drop-down อีก และ `POST /Contact/AddNewContact` ด้วยช่องทางนี้ได้ **400** `errors.ChannelId`
  (หน้ารับสายที่เปิดค้างไว้ก่อนลบจะเจอ ให้โหลดรายการใหม่)
- เรื่องเดิมยังเก็บ id นี้ บันทึกซ้ำได้ และรายงานยังแสดงชื่อ
- ลบตัวที่เป็นค่าเริ่มต้น = ไม่มีค่าเริ่มต้นที่เลือกได้ จนกว่าจะตั้งตัวอื่น

### 3.5 ค่าเริ่มต้น

ส่ง `isDefault: "T"` (เพิ่มหรือแก้) ตัวเดิมจะกลายเป็น `"F"` ให้เอง **โหลดรายการใหม่หลังบันทึกทุกครั้ง** เพราะแถวอื่นเปลี่ยนด้วย

## 4. ข้อควรรู้: Phone กับหน้ารับสาย

`lib/lookups/channel.ts` เลือกค่าเริ่มต้นจาก**ชื่อ** `"Phone"` เพราะ `ListOfValues/GetChannel` ไม่ส่ง `isDefault` ดังนั้นตอนนี้:

- **เปลี่ยนชื่อหรือลบ Phone** = หน้ารับสายและหน้าเปิดเรื่องไม่เลือกช่องทางให้ก่อน เจ้าหน้าที่ต้องเลือกเองทุกสาย
- **ตั้งช่องทางอื่นเป็นค่าเริ่มต้น** = บันทึกได้ แต่หน้ารับสายยังเลือก Phone

## 5. Error

| HTTP | เมื่อไร | Body |
|---|---|---|
| 400 | ข้อมูลผิด: `errors.NameTh` / `errors.NameEn` / `errors.IsDefault` / `errors.IsEnable` / `errors.Remark` / `errors.isEnable` (`GetChannel`) / `errors.id` | ProblemDetails |
| 401 | ไม่มี token, หมดอายุ หรือ logout แล้ว | ว่าง |
| 403 | บทบาทไม่มีสิทธิ์หน้า `Channel` เมื่อเปิด `Permissions:Enforce` ([Permission.md](Permission.md)) | `{ "statusCode": 403, "message": "ไม่มีสิทธิ์ใช้งานส่วนนี้" }` |
| 404 | ไม่มีช่องทางนี้ | `{ statusCode, message: "ไม่พบข้อมูลช่องทาง" }` แสดงให้ผู้ใช้ได้เลย |

## 6. โค้ดตัวอย่าง

`call()` ตัวเดียวกับ [Gender.md](Gender.md) ข้อ 5

```ts
export interface AdminChannel {
  id: string;
  nameTh: string;
  nameEn: string | null;
  isDefault: 'T' | 'F';
  isEnable: 'T' | 'F';
  remark: string | null;
}

type ChannelBody = { nameTh: string; nameEn?: string | null; isDefault: 'T' | 'F'; remark?: string | null };

export const getAdminChannels = () => call<AdminChannel[]>('GET', 'GetChannel');
export const addChannel = (b: ChannelBody) => call<AdminChannel>('POST', 'AddChannel', b);
export const updateChannel = (id: string, b: ChannelBody & { isEnable: 'T' | 'F' }) =>
  call<AdminChannel>('PUT', `UpdateChannel?id=${encodeURIComponent(id)}`, b);
export const deleteChannel = (id: string) =>
  call<AdminChannel>('DELETE', `DeleteChannel?id=${encodeURIComponent(id)}`);
```

หลังเพิ่ม/แก้/ลบ ให้เรียก `loadLookup('GetChannel', true)` ด้วย เพราะ drop-down ช่องทาง cache รายการไว้
