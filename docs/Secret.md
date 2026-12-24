# ตรวจข้อมูลที่บันทึก (`Secret/Services` / `Secret/Contacts` / `Secret/Service`) สำหรับ Frontend

ใช้ทำหน้า **ตรวจข้อมูล** ในหน้าผู้ดูแลระบบ: ดูว่าเรื่อง (`TblService`), สายที่รับ (`TblContact`) และงานของเรื่อง (`TblActivity`)
ถูกบันทึกลง DB ว่าอะไร โดยไม่ต้องเปิด SSMS **อ่านอย่างเดียว** ไม่มีเพิ่ม/แก้/ลบ

ทุกคอลัมน์เป็น**ค่าดิบตามที่บันทึก** และ id ทุกตัวจะมี**ชื่อคู่กัน** (`statusId` + `statusName`, `ownerId` + `ownerName`, …)
schema ไม่มี FK จึงบันทึก id ที่ไม่มีอยู่จริงได้: **id มีค่าแต่ชื่อเป็น `null` = id นั้นผิด** ให้หน้าจอเน้นสี (ดูข้อ 5)

> อ้างอิงโค้ด: `Controllers/AdminController.cs`, `Dtos/SecretServiceListRequest.cs`, `Dtos/SecretContactListRequest.cs`,
> `Dtos/SecretServiceResponse.cs`, `Dtos/SecretContactResponse.cs`, `Dtos/SecretActivityResponse.cs`, `Dtos/SecretServiceDetailResponse.cs`
>
> **เพิ่มเมื่อ 10 ธ.ค. 2026** ต้อง restart backend ก่อน (ตัวเก่าตอบ 404)

## 1. ภาพรวม

URL จาก Next.js ขึ้นต้นด้วย `/api/backend/Admin/` ทุกตัว**ต้องใช้ token** (`proxy.ts` แนบให้)

| ทำอะไร | Method และ path | สำเร็จ |
|---|---|---|
| รายการเรื่อง (แบ่งหน้า) | `GET Secret/Services?code=&createdBy=&from=&to=&isEnable=&pageNumber=&pageSize=` | 200 `PagedEnvelope<SecretService>` |
| รายการสาย (แบ่งหน้า) | `GET Secret/Contacts?id=&createdBy=&from=&to=&isService=&pageNumber=&pageSize=` | 200 `PagedEnvelope<SecretContact>` |
| รายละเอียดเรื่องเดียว | `GET Secret/Service?code=` **หรือ** `?id=` | 200 `SecretServiceDetail` |

- **รวมแถวที่ปิดใช้งาน/ลบแล้ว** (`isEnable = F`) ต่างจาก API ของหน้าปกติ เพื่อให้เห็นข้อมูลตามจริง
- เรียง: เรื่อง = `created` ใหม่สุดก่อน, สาย = `contactStart` ใหม่สุดก่อน, activity = `line`
- วันที่ทั้งหมดเป็น**เวลาไทย ไม่มี offset** เช่น `2026-12-09T15:24:04` แสดงตามที่ได้ อย่าแปลงด้วย `new Date()` แล้วเลื่อนเวลา
- **ข้อมูลมีชื่อและเบอร์ผู้โทร** ตอนนี้ใครที่ login ก็เรียกได้ (backend ยังไม่ตรวจ role) ให้ซ่อนเมนูนี้จากผู้ใช้ทั่วไป

ข้อมูล ณ 10 ธ.ค. 2026: เรื่อง 75,527 แถว, สาย 1,400 แถว

## 2. ตัวกรอง (query string)

**`Secret/Services`** — ส่งเฉพาะที่ใช้ ไม่ส่งอะไรเลย = ทุกเรื่อง

| ชื่อ | ความหมาย |
|---|---|
| `code` | เลขเรื่องบางส่วน (contains) เช่น `691209` |
| `createdBy` | `TblEmployee.Id` ของผู้สร้างเรื่อง |
| `from` / `to` | ช่วง `created` รูปแบบ `yyyy-MM-ddTHH:mm:ss` เวลาไทย **ห้ามมี `Z` หรือ offset** รวมปลายทั้งสองด้าน |
| `isEnable` | `T` / `F` ไม่ส่ง = ทั้งสองแบบ |
| `pageNumber` | เริ่มที่ 1 (ค่าเริ่มต้น 1) |
| `pageSize` | 1–100 (ค่าเริ่มต้น 20) |

**`Secret/Contacts`**

| ชื่อ | ความหมาย |
|---|---|
| `id` | `TblContact.ID` ตรงทั้งหมด |
| `createdBy` | `TblEmployee.Id` ของผู้รับสาย |
| `from` / `to` | ช่วง `contactStart` รูปแบบเดียวกับข้างบน |
| `isService` | `T` / `F` ไม่ส่ง = ทั้งหมด (สายที่บันทึกระหว่าง 9 ธ.ค. 2569 ถึงวันที่ deploy การแก้ 16 ธ.ค. อาจเป็น `null` ซึ่งไม่ตรงทั้ง `T` และ `F` ดูข้อ 3.2) |
| `pageNumber` / `pageSize` | เหมือนข้างบน |

**`Secret/Service`** — ส่ง `code` (เลขเรื่องเต็ม เช่น `69120900001`) **หรือ** `id` อย่างใดอย่างหนึ่ง ส่งทั้งคู่หรือไม่ส่งเลย = 400
ถ้าเลขเรื่องซ้ำ (schema ไม่บังคับ unique) จะได้เรื่องที่สร้างล่าสุด

## 3. รูปแบบข้อมูล

### 3.1 `SecretService`

```json
{
  "id": "66A8E783EC6F451288C5B272EF104A3C",
  "code": "69120900001",
  "categoryId": "0168B738100C4CBAB9AA45906AD4D8E6",
  "categoryName": "Contact Info",
  "serviceTitleId": "345AAC1D-96E2-F111-8E93-96F1F7A12F5E",
  "serviceTitleText": "สังคมและสวัสดิการ",
  "statusId": "60CD725EA4455BA6770FC94BC78F466F",
  "statusName": "เปิดเรื่อง",
  "statusIsType": "OPEN",
  "ownerId": "2E5E77DDA0A84D6CAC6C25B6920D628A",
  "ownerName": "นายกันตณัฐิ์ ทดสอบระบบ",
  "channelIncomingId": "332E6D76F258C8294B160C20642AB9F5",
  "channelIncomingName": "Phone",
  "channelOutgoingId": null,
  "channelOutgoingName": null,
  "callBack": "N",
  "accountId": "5A15B0A6398344718D6473C1B7DFB7CA",
  "accountName": "นายอาม ทดสอบระบบ",
  "summary": "สอบถาม test Contact Info",
  "detail": "…",
  "serviceArea": null,
  "organizationId": "835AD5E86AD540458A5B2C91D1B58BA1",
  "organizationName": "กระทรวงกลาโหม",
  "serviceReference": "01DADE829833C350D24D52B37BD09EEE",
  "serviceReferenceName": "Other Website",
  "serviceReferenceLink": "www.google.com",
  "areaId": null,
  "areaName": null,
  "remark": "test remark",
  "levelSeverityId": "2B38BAE2A423C58915F7F2FA41982A50",
  "levelSeverityName": "ปกติ",
  "levelPriorityId": "D550B0AAB78CEEE3E6C027E477932A35",
  "levelPriorityName": "3-Medium",
  "levelSecretId": "859E3EA3430F667B055476057E6993A5",
  "levelSecretName": "ปกติ",
  "contactId": null,
  "isEnable": "T",
  "dateOpened": "2026-12-09T15:17:41",
  "dateClosed": null,
  "onScene": null,
  "createdBy": "2E5E77DDA0A84D6CAC6C25B6920D628A",
  "createdByName": "นายกันตณัฐิ์ ทดสอบระบบ",
  "created": "2026-12-09T15:24:04",
  "updatedBy": "2E5E77DDA0A84D6CAC6C25B6920D628A",
  "updatedByName": "นายกันตณัฐิ์ ทดสอบระบบ",
  "updated": "2026-12-09T15:26:28"
}
```

- `statusIsType` = `OPEN` / `PENDING` / `CLOSE` … (เรื่องเปิดอยู่เมื่อเป็น `OPEN` หรือ `PENDING`)
- `callBack` = `Y` (ต้องการให้โทรกลับ), `D` (สายหลุด), อื่น ๆ ตามที่บันทึก
- `contactId` (Guid ตามที่เก็บ เช่น `c84e01ae-ecc6-405f-...` ส่วน `TblContact.ID` เก็บเป็น hex 32 ตัวพิมพ์ใหญ่) เขียนโดย `AddNewService` และ `UpdateService` ตั้งแต่ 15 ธ.ค. 2569 เรื่องก่อนหน้านั้นเป็น `null` เบอร์ผู้โทรอยู่ที่ `activities[].contactId` ของรายละเอียดด้วย
- `summary` / `detail` ยาวได้มาก ในตารางให้ตัดแสดงบรรทัดเดียว (`text-overflow: ellipsis`) แล้วให้ดูเต็มในหน้ารายละเอียด

### 3.2 `SecretContact`

```json
{
  "id": "C84E01AEECC6405FAC633E2F8ADAE48A",
  "contactDetail": "0934153694",
  "categoryId": "0168B738100C4CBAB9AA45906A100011",
  "categoryName": "New Service",
  "channelId": "332E6D76F258C8294B160C20642AB9F5",
  "channelName": "Phone",
  "regionId": "c47325a3-3aed-f111-8e93-96f1f7a12f5e",
  "regionName": "มือถือ",
  "menuIvr": null,
  "isService": null,
  "contactStart": "2026-12-09T15:13:26",
  "contactEnd": "2026-12-09T15:24:04",
  "createdBy": "2E5E77DDA0A84D6CAC6C25B6920D628A",
  "createdByName": "นายกันตณัฐิ์ ทดสอบระบบ"
}
```

`contactDetail` = เบอร์ผู้โทร, `contactEnd` = เวลายืนยันสาย และถูกเลื่อนเป็นเวลาบันทึกเรื่องเมื่อเปิดเรื่องจากสายนั้น
`regionId` เป็น Guid ตัวเล็ก (ตามที่ SQL Server ส่ง) ส่วน id อื่นเป็นตัวใหญ่

`isService` = `T` เมื่อประเภทสายอยู่กลุ่ม Service (New Service / Follow Up), `F` เมื่ออยู่กลุ่ม Non-Service (เด็กโทรเล่น, สายหลุด, …)
- สายที่บันทึกก่อน 9 ธ.ค. 2569 ถูกเติมค่าครั้งเดียวด้วย SQL
- `AddNewContact` เขียนค่านี้ให้ตั้งแต่การแก้ 16 ธ.ค. 2569 ([AddNewContact.md](AddNewContact.md) ข้อ 5) ด้วยกฎเดียวกัน
- สายที่บันทึกระหว่างนั้นเป็น `null` ("ไม่ได้บันทึก") จนกว่าจะรัน SQL เติมใน [handoff-2026-12-16.md](handoff-2026-12-16.md)

`isService = T` **ไม่ได้แปลว่าเปิดเรื่องแล้ว** (สายที่เปิดเรื่องคือสายที่มี activity ชี้มา ดูได้จากรายละเอียดเรื่อง)

`menuIvr` **ยังไม่มีโค้ดไหนเขียน** สายก่อน 9 ธ.ค. 2569 เป็น `"2"` ทุกแถว (เติมด้วย SQL) สายที่บันทึกผ่าน `AddNewContact` เป็น `null`

### 3.3 `SecretActivity`

```json
{
  "id": "d47d8ee4-a9f3-f111-8e93-96f1f7a12f5e",
  "serviceId": "66A8E783EC6F451288C5B272EF104A3C",
  "line": 1,
  "code": "69120900001",
  "contactId": "C84E01AEECC6405FAC633E2F8ADAE48A",
  "contactDetail": "0934153694",
  "categoryId": "1987E8FF8070CEFA483F881ED0CD2171",
  "categoryName": "Call - Inbound",
  "statusId": "CB0A973609E8D684F2944D92ED4126A1",
  "statusName": "ปิด",
  "statusIsType": "CLOSE",
  "dateOpened": "2026-12-09T15:17:41",
  "dateClosed": "2026-12-09T15:24:04",
  "summary": "Call Inbound",
  "detail": "เริ่มให้บริการ",
  "fileName": null,
  "hasAttachment": false,
  "ownerId": "2E5E77DDA0A84D6CAC6C25B6920D628A",
  "ownerName": "นายกันตณัฐิ์ ทดสอบระบบ",
  "groupId": null,
  "groupName": null,
  "isReceived": "T",
  "isEnable": "T",
  "createdBy": "2E5E77DDA0A84D6CAC6C25B6920D628A",
  "createdByName": "นายกันตณัฐิ์ ทดสอบระบบ",
  "created": "2026-12-09T15:24:04",
  "updatedBy": "2E5E77DDA0A84D6CAC6C25B6920D628A",
  "updatedByName": "นายกันตณัฐิ์ ทดสอบระบบ",
  "updated": "2026-12-09T15:24:04"
}
```

- ไม่ส่งไฟล์แนบ ส่งแค่ `hasAttachment` + `fileName`
- `contactDetail` = เบอร์ของ `contactId` (null = `contactId` ว่างหรือไม่มีใน `TblContact`)
- `groupId` เป็นข้อความ เช่น `"21"` ส่วน `groupName` มาจาก `TblUserGroup`
- `isEnable = F` = operation ที่ถูกลบ ยังแสดงอยู่ (ให้ขีดฆ่าหรือทำสีจาง)

### 3.4 `SecretServiceDetail`

```json
{
  "service": { /* SecretService */ },
  "contacts": [ /* SecretContact[] สายที่เรื่องหรือ activity ชี้ไป ใหม่สุดก่อน */ ],
  "activities": [ /* SecretActivity[] ทุก line รวมที่ลบแล้ว */ ]
}
```

`contacts` ว่างได้ (ข้อมูลเก่าที่ไม่มี `contactId`) ถ้า activity มี `contactId` แต่ไม่อยู่ใน `contacts` แปลว่า id นั้นผิด

### 3.5 รายการแบ่งหน้า

```json
{
  "status": "success",
  "message": "พบข้อมูล 75527 รายการ",
  "data": [ /* … */ ],
  "meta": { "pagination": { "current_page": 1, "per_page": 20, "total": 75527, "total_pages": 3777 } }
}
```

ไม่พบ = 200, `data: []`, `message: "ไม่พบข้อมูล"` (ไม่ใช่ 404) key ของ pagination เป็น snake_case

## 4. Error

| HTTP | เมื่อไร | Body |
|---|---|---|
| 400 | `errors.PageNumber`, `errors.PageSize`, `errors.From` (`from` หลัง `to` หรือรูปแบบวันที่ผิด), `errors.To` (รูปแบบผิด), `errors.isEnable`, `errors.IsService`, `errors.id` (`Secret/Service` ส่งทั้ง `id` และ `code` หรือไม่ส่งเลย) | ProblemDetails |
| 401 | ไม่มี token, หมดอายุ หรือ logout แล้ว | ว่าง |
| 403 | บทบาทไม่มีสิทธิ์หน้า `Secret` เมื่อเปิด `Permissions:Enforce` ([Permission.md](Permission.md)) | `{ "statusCode": 403, "message": "ไม่มีสิทธิ์ใช้งานส่วนนี้" }` |
| 404 | `Secret/Service` ไม่พบเรื่อง | `{ statusCode, message: "ไม่พบข้อมูลเรื่อง" }` |
| 500 | ข้อผิดพลาดฝั่ง server | อย่าพึ่งรูปแบบ |

## 5. โค้ดตัวอย่าง

```ts
type TF = 'T' | 'F';

export interface SecretService {
  id: string;
  code: string | null;
  categoryId: string | null;          categoryName: string | null;
  serviceTitleId: string;             serviceTitleText: string | null;
  statusId: string | null;            statusName: string | null;  statusIsType: string | null;
  ownerId: string | null;             ownerName: string | null;
  channelIncomingId: string | null;   channelIncomingName: string | null;
  channelOutgoingId: string | null;   channelOutgoingName: string | null;
  callBack: string | null;
  accountId: string | null;           accountName: string | null;
  summary: string | null;
  detail: string | null;
  serviceArea: string | null;
  organizationId: string | null;      organizationName: string | null;
  serviceReference: string | null;    serviceReferenceName: string | null;
  serviceReferenceLink: string | null;
  areaId: string | null;              areaName: string | null;
  remark: string | null;
  levelSeverityId: string | null;     levelSeverityName: string | null;
  levelPriorityId: string | null;     levelPriorityName: string | null;
  levelSecretId: string | null;       levelSecretName: string | null;
  contactId: string | null;
  isEnable: string | null;
  dateOpened: string | null;
  dateClosed: string | null;
  onScene: string | null;
  createdBy: string | null;           createdByName: string | null;
  created: string | null;
  updatedBy: string | null;           updatedByName: string | null;
  updated: string | null;
}

export interface SecretContact {
  id: string | null;
  contactDetail: string | null;
  categoryId: string | null;  categoryName: string | null;
  channelId: string | null;   channelName: string | null;
  regionId: string | null;    regionName: string | null;
  menuIvr: string | null;
  isService: string | null;
  contactStart: string | null;
  contactEnd: string | null;
  createdBy: string | null;   createdByName: string | null;
}

export interface SecretActivity {
  id: string;
  serviceId: string;
  line: number;
  code: string;
  contactId: string | null;   contactDetail: string | null;
  categoryId: string;         categoryName: string | null;
  statusId: string;           statusName: string | null;  statusIsType: string | null;
  dateOpened: string;
  dateClosed: string | null;
  summary: string;
  detail: string | null;
  fileName: string | null;
  hasAttachment: boolean;
  ownerId: string | null;     ownerName: string | null;
  groupId: string | null;     groupName: string | null;
  isReceived: string;
  isEnable: string;
  createdBy: string;          createdByName: string | null;
  created: string;
  updatedBy: string;          updatedByName: string | null;
  updated: string;
}

export interface SecretServiceDetail {
  service: SecretService;
  contacts: SecretContact[];
  activities: SecretActivity[];
}

export interface Paged<T> {
  status: string;
  message: string;
  data: T[];
  meta: { pagination: { current_page: number; per_page: number; total: number; total_pages: number } };
}

export type SecretServiceQuery = {
  code?: string; createdBy?: string; from?: string; to?: string; isEnable?: TF;
  pageNumber?: number; pageSize?: number;
};
export type SecretContactQuery = {
  id?: string; createdBy?: string; from?: string; to?: string; isService?: TF;
  pageNumber?: number; pageSize?: number;
};

async function get<T>(path: string, q: Record<string, unknown> = {}): Promise<T> {
  const qs = new URLSearchParams();
  for (const [k, v] of Object.entries(q)) if (v !== undefined && v !== '') qs.set(k, String(v));
  const res = await fetch(`/api/backend/Admin/${path}?${qs}`, { cache: 'no-store' });
  if (res.ok) return res.json();
  const err = await res.json().catch(() => null);
  throw new Error(err?.message ?? 'โหลดข้อมูลไม่สำเร็จ'); // 404 มี message ไทย, 400 ดู err.errors
}

export const getSecretServices = (q: SecretServiceQuery = {}) => get<Paged<SecretService>>('Secret/Services', q);
export const getSecretContacts = (q: SecretContactQuery = {}) => get<Paged<SecretContact>>('Secret/Contacts', q);
export const getSecretService = (by: { code: string } | { id: string }) =>
  get<SecretServiceDetail>('Secret/Service', by);

/** id มีค่าแต่หาชื่อไม่เจอ = บันทึก id ผิด ใช้เน้นสีแดงในตาราง */
export const isBrokenRef = (id: string | null | undefined, name: string | null | undefined) =>
  !!id && name == null;

/** วันที่จาก date picker -> query (เวลาไทย ไม่มี Z) เช่น toLocalIso(d) = "2026-12-10T00:00:00" */
export const toLocalIso = (d: Date) => {
  const p = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}T${p(d.getHours())}:${p(d.getMinutes())}:${p(d.getSeconds())}`;
};
```

แนวทางหน้าจอ:
- **2 แท็บ** "เรื่อง" / "สาย" แต่ละแท็บเป็นตาราง server-side paging (MUI DataGrid `paginationMode="server"`, ส่ง `pageNumber = page + 1`)
  จำนวนแถวทั้งหมดใช้ `meta.pagination.total` เปลี่ยนตัวกรองแล้วกลับไปหน้า 1, ช่อง `code` debounce ~300 ms
- **ห้าม `toISOString()`** สำหรับ `from`/`to` เพราะจะเป็น UTC มี `Z` (เลื่อนไป 7 ชม.) ใช้ `toLocalIso` ข้างบน
  ถ้าเลือกแค่วัน: `from = วันนั้นT00:00:00`, `to = วันนั้นT23:59:59`
- แต่ละคอลัมน์ id แสดงเป็น **ชื่อ** และ tooltip/คอลัมน์รองเป็น id ดิบ (ให้ copy ได้) ถ้า `isBrokenRef` เป็นจริงให้แสดง id เป็นสีแดง + ไอคอนเตือน
- คลิกแถวในแท็บ "เรื่อง" → dialog/หน้า รายละเอียด เรียก `getSecretService({ id: row.id })` (ใช้ `id` ดีกว่า `code` เพราะ code อาจซ้ำ)
  แสดง `service` เป็นตาราง 2 คอลัมน์ (ชื่อ field | ค่า), `activities` เป็นตารางตาม `line`, `contacts` เป็นตารางเล็กด้านล่าง
- ในแท็บ "สาย" ให้มีช่องค้นเลขเรื่องด้านบนที่เปิดรายละเอียดด้วย `getSecretService({ code })` ได้ทันที

## 6. ทดสอบ

### 6.1 REST Client / curl

ตัวอย่างอยู่ใน `ContactTogetherApi.http` ของ backend (ค้นคำว่า `Secret -`) หรือใช้ curl
(`<token>` ได้จาก `POST /Auth/login`, backend dev = `http://localhost:5018`)

```bash
# 5 เรื่องล่าสุด / เรื่องที่ปิดใช้งาน / ตามช่วงวันที่
curl -H "Authorization: Bearer <token>" "http://localhost:5018/Admin/Secret/Services?pageSize=5"
curl -H "Authorization: Bearer <token>" "http://localhost:5018/Admin/Secret/Services?isEnable=F"
curl -H "Authorization: Bearer <token>" "http://localhost:5018/Admin/Secret/Services?from=2026-12-09T00:00:00&to=2026-12-09T23:59:59"

# สายตั้งแต่ 1 ธ.ค. ที่เปิดเรื่อง
curl -H "Authorization: Bearer <token>" "http://localhost:5018/Admin/Secret/Contacts?from=2026-12-01T00:00:00&isService=T"

# รายละเอียดเรื่อง
curl -H "Authorization: Bearer <token>" "http://localhost:5018/Admin/Secret/Service?code=69120900001"
```

### 6.2 ลำดับทดสอบที่แนะนำ

1. เปิดแท็บ "เรื่อง" ไม่ใส่ตัวกรอง → ได้เรื่องล่าสุด, `total` ตรงกับจำนวนหน้า
2. เปิดเรื่องใหม่จากหน้าโทรเข้า → refresh แท็บ "เรื่อง" ต้องเห็นเป็นแถวแรก ชื่อทุกช่องที่กรอกไว้ต้องไม่เป็น null
3. คลิกเรื่องนั้น → `activities` มี Line 1 (`Call - Inbound`) ที่มี `contactId` + `contactDetail` และ `contacts` มีสายนั้น 1 แถว
4. เพิ่ม/แก้/ลบ operation ในหน้าเรื่อง → เปิดรายละเอียดใหม่ ต้องเห็น line ใหม่ / ค่าที่แก้ / `isEnable = F` ของที่ลบ
5. แท็บ "สาย" กรอง `from` เป็นวันนี้ → เห็นสายที่เพิ่งรับ, `contactEnd` ของสายที่เปิดเรื่องตรงกับ `created` ของเรื่อง
6. ใส่ `from` หลัง `to` → 400 `errors.From`, ค้น `code` ที่ไม่มีในรายละเอียด → 404 `ไม่พบข้อมูลเรื่อง`
