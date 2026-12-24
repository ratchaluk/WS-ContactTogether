# จัดการหน่วยงาน (`GetOrganization` / `AddOrganization` / `UpdateOrganization` / `DeleteOrganization`) สำหรับ Frontend

ใช้ทำเมนู **หน่วยงาน** ในหน้าผู้ดูแลระบบ: ดู เพิ่ม แก้ไข ลบหน่วยงาน (`TblOrganization`) ต้นไม้ 2 ชั้น **กระทรวง → กรม**
field เหมือน [ServiceType.md](ServiceType.md) และ [Status.md](Status.md) (`id`, `refId`, `nameTh`, `nameEn`, `remark`, `isDefault`, `isEnable`)
แต่ **`GetOrganization` แบ่งหน้า** (ข้อมูลเกือบ 400 แถว) ต่างจากชุดอื่นที่ส่งเป็น array ทั้งหมด (ดูข้อ 7)

> อ้างอิงโค้ด: `Controllers/AdminController.cs`, `Dtos/AdminOrganizationResponse.cs`, `Dtos/AdminOrganizationListItemResponse.cs`,
> `Dtos/OrganizationListRequest.cs`, `Dtos/CreateOrganizationRequest.cs`, `Dtos/UpdateOrganizationRequest.cs`
>
> **เพิ่มเมื่อ 8 ธ.ค. 2026** ต้อง restart backend ก่อน (ตัวเก่าตอบ 404)

## 1. ภาพรวม

URL จาก Next.js ขึ้นต้นด้วย `/api/backend/Admin/` ทุกตัว**ต้องใช้ token** (`proxy.ts` แนบให้)

| ทำอะไร | Method และ path | สำเร็จ |
|---|---|---|
| ดู (แบ่งหน้า) | `GET GetOrganization?search=&refId=&isEnable=&pageNumber=&pageSize=` | 200 `PagedEnvelope<AdminOrganizationRow>` รวมที่ปิดแล้ว |
| เพิ่ม | `POST AddOrganization` | 201 `AdminOrganization` |
| แก้ไข / เปิดกลับ | `PUT UpdateOrganization?id=` | 200 `AdminOrganization` |
| ลบ (ปิดใช้งาน) | `DELETE DeleteOrganization?id=` | 200 `AdminOrganization` |

**ชื่อซ้ำกับ `/ListOfValues/GetOrganization` แต่คนละตัว** drop-down ในฟอร์มเปิดเรื่อง ค้นหา และฟอร์มพนักงานใช้
`/ListOfValues/GetOrganization` เหมือนเดิม ([GetOrganization.md](GetOrganization.md)) ซึ่งส่งเฉพาะที่เปิดใช้งานและไม่มี `remark` / `isDefault` / `isEnable`
ใช้ `/Admin/GetOrganization` เฉพาะหน้าจัดการ

ข้อมูล ณ 8 ธ.ค. 2026: 395 แถว (หน่วยงานหลัก 22, หน่วยงานย่อย 373) เปิดใช้งานทั้งหมด ไม่มีตัวไหนเป็นค่าเริ่มต้น

## 2. `AdminOrganization`

```json
{
  "id": "0D26AFEE79DD44C680D3E2F606B5C52A",
  "refId": "00D1DA8C956043D5AD9B38299566A7F0",
  "nameTh": "กรมการกงสุล",
  "nameEn": "กรมการกงสุล",
  "remark": null,
  "isDefault": "F",
  "isEnable": "T"
}
```

| Field | Type | ความหมาย |
|---|---|---|
| `id` | string | รหัสหน่วยงาน (32 ตัว ตัวพิมพ์ใหญ่ ไม่มีขีด) |
| `refId` | string | หน่วยงานหลัก `refId === id` = **หน่วยงานหลัก (กระทรวง)** ไม่งั้น = **หน่วยงานย่อย (กรม)** ของกระทรวงนั้น |
| `nameTh` | string | ชื่อที่ใช้แสดง |
| `nameEn` | string \| null | ชื่ออังกฤษ ตอนนี้ทุกแถวเหมือน `nameTh` |
| `remark` | string \| null | หมายเหตุ ไม่มีที่ไหนใช้ (มีค่าอยู่แถวเดียว) |
| `isDefault` | `"T"` / `"F"` | ค่าเริ่มต้น ตอนนี้ยังไม่มีหน้าจอหรือ API ไหนใช้ (ดู 3.5) |
| `isEnable` | `"T"` / `"F"` | เปิด / ปิดใช้งาน |

`Add` / `Update` / `Delete` ตอบเป็น `AdminOrganization` ส่วนแถวของ `GetOrganization` (`AdminOrganizationRow`) มีเพิ่มอีก 1 field

| Field | Type | ความหมาย |
|---|---|---|
| `refNameTh` | string \| null | ชื่อกระทรวงของแถวนี้ (กระทรวงเองได้ชื่อตัวเอง) แสดงเป็นคอลัมน์ "กระทรวง" ได้เลยไม่ต้องหาเอง |

## 3. แต่ละ API

### 3.1 `GET GetOrganization` (แบ่งหน้า)

| Query | ค่าเริ่มต้น | ความหมาย |
|---|---|---|
| `search` | | คำในชื่อไทยหรืออังกฤษ (ตรงบางส่วน ไม่สนตัวพิมพ์เล็กใหญ่ พิมพ์ไม่ครบคำก็เจอ) ค้น**เฉพาะชื่อของแถวนั้น** ไม่ค้นชื่อกระทรวง |
| `refId` | | `id` ของกระทรวง: ได้กระทรวงนั้น**และ**กรมทั้งหมดของมัน (ทุกแถวที่ `refId` เท่ากับค่านี้) |
| `isEnable` | | `T` = เปิด, `F` = ปิด, ไม่ส่ง = ทั้งหมด |
| `pageNumber` | 1 | หน้าที่ต้องการ เริ่มที่ 1 เกินหน้าสุดท้ายได้ `data: []` |
| `pageSize` | 20 | 1–100 |

ตัวกรองที่ส่งหลายตัวต้องตรงทุกตัว ตอบเป็นรูปแบบเดียวกับ `GetAllEmployee` และรายงาน:

```json
{
  "status": "success",
  "message": "พบข้อมูล 16 รายการ",
  "data": [
    { "id": "00D1DA8C956043D5AD9B38299566A7F0", "refId": "00D1DA8C956043D5AD9B38299566A7F0", "refNameTh": "กระทรวงการต่างประเทศ",
      "nameTh": "กระทรวงการต่างประเทศ", "nameEn": "กระทรวงการต่างประเทศ", "remark": null, "isDefault": "F", "isEnable": "T" },
    { "id": "0D26AFEE79DD44C680D3E2F606B5C52A", "refId": "00D1DA8C956043D5AD9B38299566A7F0", "refNameTh": "กระทรวงการต่างประเทศ",
      "nameTh": "กรมการกงสุล", "nameEn": "กรมการกงสุล", "remark": null, "isDefault": "F", "isEnable": "T" }
  ],
  "meta": { "pagination": { "current_page": 1, "per_page": 20, "total": 16, "total_pages": 1 } }
}
```

- `message` แสดงให้ผู้ใช้ได้ (`พบข้อมูล N รายการ` / `ไม่พบข้อมูล`) ไม่พบข้อมูลก็ยังเป็น 200 `data: []`
- key ของ `pagination` เป็น snake_case
- **เรียงเป็นกลุ่มตามชื่อกระทรวง**: กระทรวงขึ้นก่อน แล้วกรมของมันเรียงตามชื่อ แล้วกระทรวงถัดไป กลุ่มหนึ่งอาจข้ามหน้าได้
  ตารางจึงควรมีคอลัมน์ `refNameTh` และระบุว่าแถวไหนเป็นกระทรวง (`refId === id`)
- ค้นด้วย `search` แล้วกรมที่ตรงจะมาโดยไม่มีกระทรวงของมัน (ถ้าชื่อกระทรวงไม่ตรง) ดูชื่อกระทรวงที่ `refNameTh`
- ชื่อกรมซ้ำข้ามกระทรวงได้ (เช่น "สำนักงานรัฐมนตรี" อยู่ใต้ 16 กระทรวง) จึงต้องแสดง `refNameTh` ประกอบเสมอ

**drop-down "อยู่ใต้กระทรวง" ในฟอร์มเพิ่ม และตัวกรองกระทรวง** ไม่ต้องใช้ API นี้: ใช้ `/ListOfValues/GetOrganization` แล้วเอาแถวที่ `refId === id`
(ได้ทุกกระทรวงที่เปิดอยู่ในครั้งเดียว ซึ่งเป็นตัวที่ `AddOrganization` รับพอดี)

### 3.2 `POST AddOrganization`

```json
{ "refId": "00D1DA8C956043D5AD9B38299566A7F0", "nameTh": "ชื่อหน่วยงาน", "nameEn": null, "remark": null, "isDefault": "F" }
```

| Field | บังคับ | กฎ |
|---|---|---|
| `refId` | | ไม่ส่ง / `null` / `""` = **หน่วยงานหลัก (กระทรวง)** ส่ง = **หน่วยงานย่อย (กรม)** ต้องเป็น `id` ของ**หน่วยงานหลักที่เปิดใช้งาน** (มีได้ 2 ชั้น ส่ง id ของกรมได้ 400) **แก้ทีหลังไม่ได้** |
| `nameTh` | ✔ | ไม่ว่าง ไม่เกิน 200 ตัวอักษร ตัดช่องว่างหัวท้ายให้ ซ้ำได้ |
| `nameEn` | | ไม่เกิน 200 ตัวอักษร ไม่ส่ง / `null` / `""` = ใช้ชื่อไทย (เหมือนระบบเดิม) |
| `remark` | | ไม่เกิน 255 ตัวอักษร ไม่ส่ง / `""` = `null` |
| `isDefault` | | `T` / `F` ไม่ส่ง = `F` |

`id` ระบบออกให้ แถวใหม่เปิดใช้งานทันที

**เพิ่มกระทรวงใหม่แล้วควรเพิ่มกรมใต้มันด้วย:** เรื่องเดิมเกือบทั้งหมดเก็บ id ของกรม และ drop-down หน่วยงานของฟอร์มเปิดเรื่อง (`organizationOptions`)
แสดงกระทรวงที่ยังไม่มีกรมเป็นตัวเลือกเองได้ แต่ถ้าเพิ่มกรมทีหลัง ตัวกระทรวงจะกลายเป็นหัวกลุ่มที่เลือกไม่ได้

### 3.3 `PUT UpdateOrganization?id=`

```json
{ "nameTh": "ชื่อใหม่", "nameEn": null, "remark": null, "isDefault": "F", "isEnable": "T" }
```

- **ต้องส่ง `nameTh`, `isDefault`, `isEnable` ทุกครั้ง** (ขาด = 400) `nameEn` ไม่ส่ง / `null` / `""` = **เปลี่ยนเป็นชื่อไทย**
- `remark` ไม่ส่ง / `null` = **คงเดิม**, `""` = ล้าง
- **ย้ายกรมไปกระทรวงอื่นไม่ได้** (`refId` ส่งมาก็ไม่มีผล) ถ้าเพิ่มผิดที่ให้ลบแล้วเพิ่มใหม่
- เปิดแถวที่ลบไปแล้วกลับด้วย `isEnable: "T"` กรมจะเปิดได้เมื่อกระทรวงของมันเปิดอยู่ ไม่งั้น 409
- ปิดด้วย `isEnable: "F"` ใช้กฎเดียวกับ 3.4 (ปิดกระทรวง = ปิดกรมใต้มันด้วย)
- แก้ชื่อแล้วมีผลกับเรื่องเก่า หน้ารายละเอียดเรื่อง และรายงานย้อนหลังทันที (ทุกที่เก็บ id แล้วค่อยดึงชื่อ)
- ส่งค่าเดิมทุกช่อง = ไม่มีอะไรเปลี่ยน ได้ 200

### 3.4 `DELETE DeleteOrganization?id=`

**ไม่ได้ลบแถวจริง** แค่ปิดใช้งาน (`isEnable = "F"`) ลบซ้ำได้ 200 **ลบได้แม้มีเรื่องหรือพนักงานอ้างอยู่** จึงควรถามยืนยันก่อน

| ที่ไหน | ผลหลังลบ |
|---|---|
| drop-down หน่วยงาน (`/ListOfValues/GetOrganization`) | ไม่แสดงอีก เลือกใหม่ไม่ได้ |
| เรื่องเดิม / พนักงานเดิมที่อ้างหน่วยงานนี้ | ยังเก็บ id เดิม หน้ารายละเอียดเรื่องและรายงานยังแสดงชื่อ บันทึกเรื่องเดิมซ้ำได้ |
| ฟอร์มแก้เรื่อง / แก้พนักงาน | ค่าที่ปิดแล้วไม่อยู่ในตัวเลือก ให้ frontend แสดงชื่อเดิมไว้ (ไม่ล้างค่า) ไม่งั้นผู้ใช้จะเห็นช่องว่าง |

**ลบกระทรวง = ปิดกรมที่ยังเปิดอยู่ใต้มันทั้งหมดด้วย** เหมือนระบบเดิม (ตั้งแต่ 10 ธ.ค. 2026 เดิมตอบ 409)
กระทรวงหนึ่งมีกรม 8–29 ตัว กล่องยืนยันควรบอกจำนวนกรมที่จะถูกปิดไปด้วย (นับจาก `GetOrganization?refId=`)
response คือกระทรวงตัวเดียว หลังลบให้โหลดตารางใหม่เพื่อเห็นกรมที่ถูกปิด
**เปิดกระทรวงกลับ = เปิดเฉพาะกระทรวง** กรมยังปิดอยู่ ต้องเปิดกลับทีละตัวด้วย `UpdateOrganization`

### 3.5 ค่าเริ่มต้น

ยังไม่มีหน้าจอหรือ API ไหนใช้ `isDefault` ของหน่วยงาน (drop-down เริ่มที่ "ยังไม่เลือก") เก็บไว้ตามระบบเดิม
ถ้าจะแสดงในฟอร์ม: เปลี่ยนจาก `"F"` เป็น `"T"` แล้วตัวอื่นใน**กลุ่มเดียวกัน**จะกลายเป็น `"F"`
(กลุ่ม = กระทรวงทั้งหมด หรือกรมใต้กระทรวงเดียวกัน) **โหลดรายการใหม่หลังบันทึกทุกครั้ง**

## 4. Error

| HTTP | เมื่อไร | Body |
|---|---|---|
| 400 | ข้อมูลผิด: `errors.NameTh` / `errors.NameEn` / `errors.Remark` / `errors.RefId` (ไม่ใช่กระทรวงที่เปิดอยู่) / `errors.IsDefault` / `errors.IsEnable` / `errors.isEnable`, `errors.PageNumber`, `errors.PageSize` (query ของ `GetOrganization`) / `errors.id` (ไม่ส่ง `id`) / JSON ผิดรูป | ProblemDetails |
| 401 | ไม่มี token, หมดอายุ หรือ logout แล้ว | ว่าง |
| 403 | บทบาทไม่มีสิทธิ์หน้า `Organization` เมื่อเปิด `Permissions:Enforce` ([Permission.md](Permission.md)) | `{ "statusCode": 403, "message": "ไม่มีสิทธิ์ใช้งานส่วนนี้" }` |
| 404 | ไม่มีหน่วยงาน id นี้ | `{ statusCode, message: "ไม่พบข้อมูลหน่วยงาน" }` |
| 409 | เปิดกรมกลับทั้งที่กระทรวงยังปิดอยู่ | `{ statusCode, message: "เปิดใช้งานไม่ได้ เพราะหน่วยงานหลักปิดใช้งานอยู่" }` |
| 500 | ข้อผิดพลาดฝั่ง server | อย่าพึ่งรูปแบบ |

ข้อความ 404 / 409 เป็นภาษาไทย แสดงให้ผู้ใช้ได้เลย

## 5. โค้ดตัวอย่าง

```ts
export interface AdminOrganization {
  id: string;
  refId: string;
  nameTh: string;
  nameEn: string | null;
  remark: string | null;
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
  throw new Error(err?.message ?? 'ทำรายการไม่สำเร็จ'); // 404 / 409 มี message ไทย, 400 ดู err.errors
}

type OrganizationBody = { nameTh: string; nameEn?: string | null; remark?: string | null; isDefault: 'T' | 'F' };

export interface AdminOrganizationRow extends AdminOrganization {
  refNameTh: string | null;
}

export interface Paged<T> {
  status: string;
  message: string;
  data: T[];
  meta: { pagination: { current_page: number; per_page: number; total: number; total_pages: number } };
}

export type OrganizationQuery = {
  search?: string;
  refId?: string;
  isEnable?: 'T' | 'F';
  pageNumber?: number; // เริ่มที่ 1
  pageSize?: number; // 1–100
};

export const getAdminOrganizations = (q: OrganizationQuery = {}) => {
  const qs = new URLSearchParams();
  for (const [k, v] of Object.entries(q)) if (v !== undefined && v !== '') qs.set(k, String(v));
  return call<Paged<AdminOrganizationRow>>('GET', `GetOrganization?${qs}`);
};
export const addOrganization = (b: OrganizationBody & { refId?: string | null }) =>
  call<AdminOrganization>('POST', 'AddOrganization', b);
export const updateOrganization = (id: string, b: OrganizationBody & { isEnable: 'T' | 'F' }) =>
  call<AdminOrganization>('PUT', `UpdateOrganization?id=${encodeURIComponent(id)}`, b);
export const deleteOrganization = (id: string) =>
  call<AdminOrganization>('DELETE', `DeleteOrganization?id=${encodeURIComponent(id)}`);
```

ตัวอย่างการใช้: ตาราง server-side paging (เช่น MUI DataGrid `paginationMode="server"`) ส่ง `pageNumber = page + 1`
ช่องค้นหาให้ debounce ~300 ms และกลับไปหน้า 1 ทุกครั้งที่ `search` / `refId` / `isEnable` เปลี่ยน
จำนวนแถวทั้งหมดของตารางใช้ `meta.pagination.total`

หลังเพิ่ม/แก้/ลบ ให้โหลดหน้าปัจจุบันของ `/Admin/GetOrganization` ใหม่ และเรียก `loadLookup('GetOrganization', true)`
เพราะ drop-down หน่วยงาน cache รายการไว้ (เอกสารเดิมบอกว่าโหลดครั้งเดียวต่อ session ได้ ตอนนี้ข้อมูลเปลี่ยนได้แล้ว)

## 6. ทดสอบ

### 6.1 REST Client / curl

ตัวอย่างอยู่ใน `ContactTogetherApi.http` ของ backend (ค้นคำว่า `Organization management`) หรือใช้ curl
(`<token>` ได้จาก `POST /Auth/login`, backend dev = `http://localhost:5018`)

```bash
# หน้าแรก 20 แถว / หน้า 2 / ค้นชื่อ / เฉพาะกระทรวงการต่างประเทศ / เฉพาะที่ปิด
curl "http://localhost:5018/Admin/GetOrganization" -H "Authorization: Bearer <token>"
curl "http://localhost:5018/Admin/GetOrganization?pageNumber=2&pageSize=20" -H "Authorization: Bearer <token>"
curl -G "http://localhost:5018/Admin/GetOrganization" --data-urlencode "search=สำนักงานรัฐ" -H "Authorization: Bearer <token>"
curl "http://localhost:5018/Admin/GetOrganization?refId=00D1DA8C956043D5AD9B38299566A7F0" -H "Authorization: Bearer <token>"
curl "http://localhost:5018/Admin/GetOrganization?isEnable=F" -H "Authorization: Bearer <token>"

# เพิ่มกระทรวง (ไม่ส่ง refId)
curl -X POST "http://localhost:5018/Admin/AddOrganization" -H "Authorization: Bearer <token>" \
  -H "Content-Type: application/json" -d '{"nameTh":"ทดสอบ กระทรวง","isDefault":"F"}'

# เพิ่มกรมใต้กระทรวงที่เพิ่งเพิ่ม (refId = id ที่ได้จากข้างบน)
curl -X POST "http://localhost:5018/Admin/AddOrganization" -H "Authorization: Bearer <token>" \
  -H "Content-Type: application/json" -d '{"refId":"<id กระทรวง>","nameTh":"ทดสอบ กรม","isDefault":"F"}'

# แก้ไข
curl -X PUT "http://localhost:5018/Admin/UpdateOrganization?id=<id>" -H "Authorization: Bearer <token>" \
  -H "Content-Type: application/json" -d '{"nameTh":"ทดสอบ กรม (แก้)","isDefault":"F","isEnable":"T"}'

# ลบ
curl -X DELETE "http://localhost:5018/Admin/DeleteOrganization?id=<id>" -H "Authorization: Bearer <token>"
```

**ใช้หน่วยงานที่เพิ่มขึ้นมาเองในการทดสอบ** อย่าลบหรือแก้ชื่อหน่วยงานจริง เพราะมีผลกับเรื่องเก่าและรายงานทันที
ลบแถวทดสอบออกจาก DB ไม่ได้ทาง API (ลบ = ปิดใช้งาน) ตั้งชื่อขึ้นต้นด้วย "ทดสอบ" ให้หาง่าย

### 6.2 ลำดับทดสอบที่แนะนำ

| # | ทำ | ผลที่ควรได้ |
|---|---|---|
| 1 | `GET GetOrganization` (ไม่ส่ง query) | 200 `data` 20 แถว, `total` ~395, `total_pages` 20, แถวแรกเป็นกระทรวง (`refId === id`) ตามด้วยกรมของมัน |
| 1.1 | `?pageNumber=20` / `?pageNumber=99` | หน้าสุดท้ายได้แถวที่เหลือ / เกินหน้าได้ 200 `data: []` (`total` เท่าเดิม) |
| 1.2 | `?search=สำนักงานรัฐ` | 19 แถว (ณ 8 ธ.ค.) ทุกแถวมี `refNameTh` |
| 1.3 | `?refId=00D1DA8C956043D5AD9B38299566A7F0` | 16 แถว: กระทรวงการต่างประเทศขึ้นก่อน ตามด้วยกรม 15 ตัว |
| 1.4 | `?pageSize=101` / `?pageNumber=0` / `?isEnable=X` | 400 `errors.PageSize` / `errors.PageNumber` / `errors.isEnable` |
| 1.5 | `?search=ไม่มีชื่อนี้แน่นอน` | 200 `data: []`, `message: "ไม่พบข้อมูล"` |
| 2 | `AddOrganization` ไม่ส่ง `refId` ชื่อ "ทดสอบ กระทรวง" | 201 `refId === id`, `isEnable: "T"`, `nameEn` = ชื่อไทย |
| 3 | `AddOrganization` `refId` = id จากข้อ 2 ชื่อ "ทดสอบ กรม" | 201 `refId` = id กระทรวง |
| 4 | `AddOrganization` `refId` = id **กรม** จากข้อ 3 | 400 `errors.RefId` (มีได้ 2 ชั้น) |
| 5 | `AddOrganization` ไม่ส่ง `nameTh` | 400 `errors.NameTh` |
| 6 | `UpdateOrganization` กรมข้อ 3 เปลี่ยนชื่อ ส่ง `remark: "abc"` | 200 ชื่อและ remark ใหม่ |
| 7 | `UpdateOrganization` กรมข้อ 3 ไม่ส่ง `remark` | 200 `remark` ยังเป็น `"abc"` |
| 8 | `DeleteOrganization` กระทรวงข้อ 2 | 200 กระทรวง `isEnable: "F"` |
| 9 | `GET GetOrganization?refId=<id ข้อ 2>` | กรมข้อ 3 ก็เป็น `isEnable: "F"` ด้วย (`updatedBy` = ผู้ลบ) |
| 10 | `/ListOfValues/GetOrganization` | ไม่มีสองแถวทดสอบแล้ว |
| 11 | `UpdateOrganization` กรมข้อ 3 `isEnable: "T"` (กระทรวงยังปิด) | **409** "เปิดใช้งานไม่ได้ เพราะหน่วยงานหลักปิดใช้งานอยู่" |
| 12 | `UpdateOrganization` กระทรวงข้อ 2 `isEnable: "T"` | 200 แต่กรมข้อ 3 ยังปิดอยู่ (ดูด้วย `?refId=`) |
| 12.1 | ทำข้อ 11 ซ้ำ | 200 กรมเปิดแล้ว |
| 12.2 | `AddNewService` ใส่ `organizationId` = กรมที่ปิดอยู่ (ทำหลังข้อ 15) | 400 `errors.OrganizationId` |
| 13 | `DeleteOrganization?id=ไม่มีจริง` | 404 "ไม่พบข้อมูลหน่วยงาน" |
| 14 | เรียกโดยไม่มี token | 401 |

| 15 | `DeleteOrganization` กระทรวงข้อ 2 อีกครั้ง | 200 กรมข้อ 3 ปิดตามไปด้วย (จบการทดสอบ ไม่ต้องลบกรมเอง) |

## 7. ใช้กับ `MasterManager` ของหน้า admin

`Add` / `Update` / `Delete` ตั้งชื่อและ field ตามแบบ `Get/Add/Update/Delete{endpoint}` ของ `lib/admin/spec.ts` แล้ว
**แต่ `GetOrganization` แบ่งหน้า** ขณะที่ `MasterManager` ตอนนี้โหลด `Get{endpoint}` เป็น array ทั้งก้อนแล้วต่อต้นไม้เอง
จึงต้องให้ `MasterManager` รองรับ server-side paging (ส่ง `pageNumber` / `pageSize` / `search` อ่าน `data` + `meta.pagination.total`
แสดงแบบตารางมีคอลัมน์ `refNameTh` แทนต้นไม้) หรือทำหน้าหน่วยงานแยกเหมือน `GroupManager`
ส่วนอื่นของ spec ใช้ได้ตามนี้ (เพิ่ม `'organization'` ใน `MasterKey` ของ `types/admin.ts`)

```ts
organization: {
  key: 'organization',
  noun: 'หน่วยงาน',
  endpoint: 'Organization',
  tree: true,
  sets: [{ key: '', label: '', hint: 'กระทรวง → กรม (2 ชั้น) — ฟอร์มเปิดเรื่องเลือกได้เฉพาะกรม', maxDepth: 2 }],
  remark: { label: 'หมายเหตุ', column: 'หมายเหตุ', helper: 'ไม่เกิน 255 ตัวอักษร เว้นว่างได้' },
  deleteNote: () => 'เลือกในฟอร์มเปิดเรื่อง / ค้นหา / พนักงานไม่ได้อีก — เรื่องเดิม พนักงานเดิม และรายงานยังแสดงชื่อนี้',
  lookups: () => ['GetOrganization']
}
```

และเปลี่ยนเมนู `organization` ใน `app/(portal)/admin/_data/master-data.ts` จาก `crud('หน่วยงาน', 'GET /ListOfValues/GetOrganization')`
ไปใช้ตัวจัดการนี้
