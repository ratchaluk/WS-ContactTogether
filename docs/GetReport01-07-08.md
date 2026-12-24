# รายงาน 01, 07, 08 (`GetReport01` / `GetReport07` / `GetReport08`) สำหรับ Frontend

> อัปเดต 3 ธ.ค. 2569 หลัง PR #40 (เพิ่มรายงาน 08 และ field `title`, `aRegion`)
> อ้างอิงโค้ด: `Controllers/ReportController.cs`, `Dtos/RequestModel.cs`, `Dtos/ResponseModel.cs`
> กติกากลางของรายงานทุกตัว (รูปแบบวันที่, การแบ่งหน้า, error, ตัวอย่าง `fetchReport`, export) อยู่ใน [report-api.md](report-api.md)
> เอกสารนี้เขียนเฉพาะสามตัวนี้และสิ่งที่เปลี่ยน

---

## 1. มีอะไรเปลี่ยน

| | ก่อน | ตอนนี้ |
|---|---|---|
| รายงาน 08 | ไม่มี | **ใหม่** `POST /Report/GetReport08` รายงาน SR ตามหัวข้อเรื่อง (`p_ServiceTitle`) |
| `title` | ไม่มี | **ใหม่** ชื่อหัวข้อเรื่องของ SR (`TblServiceTitles.ServiceTitleText`) |
| `aRegion` | ไม่มี | **ใหม่** ภูมิภาคของเบอร์ผู้ติดต่อ (`aNumber`) เช่น `"มือถือ"`, `"ใต้"` |

ทั้งสาม field มีใน JSON ของรายงาน 01, 07, 08 (ใช้ DTO เดียวกัน) แต่**ค่าที่ได้ไม่เหมือนกัน**:

| Field | รายงาน 01 | รายงาน 07 | รายงาน 08 |
|---|---|---|---|
| `title` | มีค่า (ไม่มีหัวข้อ = `""`) | **`null` เสมอ** (backend ยังไม่ได้เติม) | มีค่า |
| `aRegion` | มีค่า (ไม่มี = `""`) | **`null` เสมอ** (backend ยังไม่ได้เติม) | มีค่า (ไม่มี = `""`) |

ตอนนี้ยังไม่ต้องแสดงคอลัมน์หัวข้อเรื่องและภูมิภาคในรายงาน 07 ถ้าใช้ตารางร่วมกันให้แสดง `value || "-"`

field อื่นเหมือนเดิมทุกตัว frontend ที่ใช้ `ServiceRequestRow` อยู่แล้ว**ไม่พัง** แค่เพิ่ม 2 field ใน type

---

## 2. ภาพรวม

| | รายงาน 01 | รายงาน 07 | รายงาน 08 |
|---|---|---|---|
| Endpoint | `POST /Report/GetReport01` | `POST /Report/GetReport07` | `POST /Report/GetReport08` |
| คือ | SR ทุกเรื่องที่สร้างในช่วงเวลา | SR ของประเภทบริการที่เลือก | SR ของหัวข้อเรื่องที่เลือก |
| field เพิ่ม (บังคับ) | – | `p_Service` | `p_ServiceTitle` |
| ตัด SR สถานะกลุ่ม "ยกเลิก" ออก | ✅ ตัด | ❌ ไม่ตัด | ❌ ไม่ตัด |
| `data[]` | `ServiceRequestRow` | `ServiceRequestRow` | `ServiceRequestRow` |
| เรียงตาม | `code` | `code` | `code` |
| Export PDF / Excel | `ExportReport01` | `ExportReport07` | **ยังไม่มี** |

- ทุกตัวกรองด้วย **วันเวลาที่สร้าง SR** (`TblService.Created`) ในช่วง `p_Start` ถึง `p_Finish` (รวมปลายทั้งสองด้าน) และเฉพาะ SR ที่ไม่ถูกลบ
- "สถานะกลุ่มยกเลิก" ที่รายงาน 01 ตัดออก คือสถานะทุกตัวใต้ **ยกเลิก** (`1B751556C1458196BA0EB37037415A25`) เช่น ยกเลิก,
  โทรผิด, โทรเล่น-…, สัญญาณไม่ชัดเจน, สายหลุด, ทำซ้ำ ([GetStatus.md](GetStatus.md)) รายงาน 07/08 ยังรวมสถานะเหล่านี้อยู่
  ยอดของรายงาน 01 จึงอาจน้อยกว่าผลรวมของ 07 ทุกประเภท
- Auth: **ต้องใช้ token** (ตั้งแต่ 24 ธ.ค. 2026) และสิทธิ์หน้า `Report` เมื่อเปิด `Permissions:Enforce` ([Permission.md](Permission.md))
- URL จาก Next.js: `/api/backend/Report/GetReport08` (ผ่าน rewrite เหมือนรายงานอื่น)

---

## 3. Request

### 3.1 Field กลาง (ทั้งสามตัว)

| Field | Type | บังคับ | ค่าเริ่มต้น | กติกา |
|---|---|---|---|---|
| `p_Start` | string | ✅ | – | `yyyy-MM-ddTHH:mm:ss` เวลาไทย ไม่มี `Z` / offset (วินาทีไม่บังคับ) |
| `p_Finish` | string | ✅ | – | รูปแบบเดียวกัน รวมค่านี้ด้วย ต้องไม่น้อยกว่า `p_Start` |
| `pageNumber` | number | – | `1` | `>= 1` |
| `pageSize` | number | – | `20` | `1`–`200` |

ห้ามใช้ `date.toISOString()` และห้ามใช้ปี พ.ศ. รายละเอียดดู [report-api.md ข้อ 2.2](report-api.md#22-กติกาวันที่-อ่านก่อนเขียนโค้ด)

### 3.2 รายงาน 01

```json
{
  "p_Start": "2026-07-01T00:00:00",
  "p_Finish": "2026-07-31T23:59:59",
  "pageNumber": 1,
  "pageSize": 20
}
```

### 3.3 รายงาน 07: `p_Service`

```json
{
  "p_Start": "2026-07-01T00:00:00",
  "p_Finish": "2026-07-31T23:59:59",
  "p_Service": "0168B738100C4CBAB9AA45906AD4D8E5",
  "pageNumber": 1,
  "pageSize": 20
}
```

| Field | บังคับ | ความหมาย |
|---|---|---|
| `p_Service` | ✅ | `TblCategory.Id` ของประเภทบริการ เทียบกับประเภทของ SR **ตรงตัว** (ตัวอย่างคือ Q&A) |

- เอา id จาก `GET /ListOfValues/GetCategory` (ชื่อเดิม `GetServiceType` ลบแล้วเมื่อ 10 ธ.ค. 2026) เลือกเฉพาะ `categoryType === "SERVICE"`
  ที่เป็น**ระดับบนสุด** (`refId === id`) เช่น Q&A, Claim, Literature, Contact Info
- ส่ง id ของประเภทย่อยได้ แต่จะได้เฉพาะ SR ที่บันทึกด้วยประเภทย่อยนั้นพอดี ไม่รวมประเภทอื่นใต้มัน
- ตัวพิมพ์เล็ก/ใหญ่ไม่มีผล (backend แปลงเป็นตัวใหญ่ให้)

### 3.4 รายงาน 08: `p_ServiceTitle` (ใหม่)

```json
{
  "p_Start": "2026-07-01T00:00:00",
  "p_Finish": "2026-12-31T23:59:59",
  "p_ServiceTitle": "345AAC1D-96E2-F111-8E93-96F1F7A12F5E",
  "pageNumber": 1,
  "pageSize": 20
}
```

| Field | บังคับ | ความหมาย |
|---|---|---|
| `p_ServiceTitle` | ✅ | `id` ของหัวข้อเรื่อง (`TblServiceTitles.Id`) เทียบกับหัวข้อเรื่องของ SR ตรงตัว |

- เอา id จาก **`GET /ListOfValues/GetServiceTitle`** (`[{ id, serviceTitleText }]`) ตัวเดียวกับ drop-down หัวข้อเรื่องของหน้าเปิดเรื่อง
- id เป็น GUID **มีขีด** เช่น `345AAC1D-96E2-F111-8E93-96F1F7A12F5E` ส่งตามที่ได้จาก `GetServiceTitle` ได้เลย
  - ตัวพิมพ์เล็กใช้ได้ (backend แปลงเป็นตัวใหญ่ให้)
  - **ตัดขีดออกแล้วจะไม่เจอข้อมูลเลย** (ได้ 200 `ไม่พบข้อมูล` ไม่ใช่ 400)
- ส่ง id ที่ไม่มีอยู่จริง → 200 `data: []` ไม่ใช่ 400

---

## 4. Response — HTTP 200

รูปเดียวกับรายงานอื่น:

```json
{
  "status": "success",
  "message": "พบข้อมูล 10 รายการ",
  "data": [ /* ServiceRequestRow */ ],
  "meta": { "pagination": { "current_page": 1, "per_page": 20, "total": 10, "total_pages": 1 } }
}
```

- ไม่มีข้อมูล = 200, `data: []`, `message: "ไม่พบข้อมูล"`, `total_pages: 0`
- `message` เป็นภาษาไทย แสดงผู้ใช้ได้

### 4.1 `ServiceRequestRow`

ตัวอย่างจากรายงาน 08 (ค่าส่วนตัวเปลี่ยนเป็นตัวอย่าง):

```json
{
  "code": "69111800002",
  "summary": "สอบถาม เส้นทาง การเดินรถ",
  "title": "สังคมและสวัสดิการ",
  "detail": "แนะนำ เส้นทาง การเดินรถ",
  "srReferenceLink": null,
  "srOpened": "2026-11-18T11:29:53",
  "srClosed": "",
  "srRequireCallBack": "N",
  "created": "2026-11-18T11:29:53",
  "aNumber": "0812345678",
  "aRegion": "มือถือ",
  "channelName": "Phone",
  "srTypeName": "Contact Info",
  "srReference": "",
  "srStatusName": "เปิดเรื่อง",
  "createdUName": "agent01",
  "createrName": "นายตัวอย่าง ทดสอบ",
  "skillAgentCreated": 2,
  "ownerUName": "agent01",
  "ownerName": "นายตัวอย่าง ทดสอบ",
  "lastUpdatedUName": "agent01",
  "updateName": "นายตัวอย่าง ทดสอบ",
  "subOrgId": "00E071487E1343B987C548DEDAE71348",
  "subOrgName": "หน่วยงานย่อย",
  "mainOrgId": "00E071487E1343B987C548DEDAE71118",
  "mainOrgName": "หน่วยงานหลัก",
  "contactName": "นายผู้ติดต่อ ตัวอย่าง",
  "gender": "ชาย",
  "remark": null
}
```

| Field | ความหมาย |
|---|---|
| `code` | เลขที่ SR |
| `title` 🆕 | หัวข้อเรื่อง (`""` ถ้า SR ไม่มีหัวข้อ, `null` เสมอในรายงาน 07) |
| `summary` / `detail` | สรุปเรื่อง / รายละเอียด |
| `srOpened` / `srClosed` | วันเปิด / ปิด SR `yyyy-MM-ddTHH:mm:ss` หรือ `""` ถ้ายังไม่ปิด |
| `created` | วันเวลาที่สร้าง SR (ใช้กรองช่วงเวลา) |
| `srRequireCallBack` | `"Y"` ต้องโทรกลับ, `"D"` สายหลุด, `"N"` ไม่ต้องการ |
| `aNumber` | เบอร์ผู้ติดต่อจากการรับสาย (`""` ถ้าไม่มี เช่น SR ที่ไม่ได้มาจากสายโทร) |
| `aRegion` 🆕 | ภูมิภาคของ `aNumber` จากข้อมูลติดต่อของผู้ติดต่อ เช่น `"มือถือ"`, `"ตะวันออกเฉียงเหนือ"`, `"ใต้"` (`""` ถ้าไม่มี, `null` เสมอในรายงาน 07) |
| `channelName` | ช่องทางที่รับเรื่อง |
| `srTypeName` | ประเภทบริการของ SR |
| `srReference` / `srReferenceLink` | ที่มาข้อมูล / ลิงก์ที่มาข้อมูล |
| `srStatusName` | สถานะ SR |
| `createdUName` / `createrName` | user name / ชื่อผู้สร้าง |
| `skillAgentCreated` | `1` = ผู้สร้างเป็นทีม Claim, `2` = ไม่ใช่ |
| `ownerUName` / `ownerName` | user name / ชื่อผู้รับผิดชอบ |
| `lastUpdatedUName` / `updateName` | user name / ชื่อผู้แก้ไขล่าสุด |
| `mainOrgId` / `mainOrgName` | หน่วยงานหลัก |
| `subOrgId` / `subOrgName` | หน่วยงานรองของ SR |
| `contactName` / `gender` | ชื่อ / เพศของผู้ติดต่อ |
| `remark` | หมายเหตุ |

ชื่อ field ของสามรายงานนี้ (`createrName`, `updateName`, `createdUName` …) **ต่างจากรายงาน 02/03/04**
(`creatorName`, `updaterName`, `createdUname` …) ดู [report-api.md ข้อ 3.2](report-api.md#32-แถวของแต่ละรายงาน)

### 4.2 แถวซ้ำ และ row id

- SR หนึ่งเรื่องอาจมี**หลายแถว** ถ้ามีงานหลายรายการที่เบอร์ผู้ติดต่อต่างกัน
- ในข้อมูลจริงมี SR คนละเรื่องที่ใช้ `code` ซ้ำกันอยู่ (ข้อมูลทดสอบ / ข้อมูลเก่า)
- จึง**ใช้ `code` หรือ `` `${code}-${aNumber}` `` เป็น row id ไม่ได้** ให้ใช้ลำดับแถวแทน:

```tsx
const rows = result.data.map((r, i) => ({
  ...r,
  _rowId: (pageNumber - 1) * pageSize + i, // ไม่ซ้ำภายในผลลัพธ์ชุดเดียว
}));
<DataGrid rows={rows} getRowId={(r) => r._rowId} paginationMode="server" rowCount={total} />;
```

---

## 5. Error

| HTTP | เมื่อไร | Body |
|---|---|---|
| 400 | ไม่ส่งวันที่ / รูปแบบผิด / start > finish / `pageNumber`, `pageSize` ผิด / ไม่ส่ง `p_Service` (07) / ไม่ส่ง `p_ServiceTitle` (08) / JSON พัง | ProblemDetails |
| 401 | ไม่มี token หรือ session หมด | ว่าง |
| 403 | บทบาทไม่มีสิทธิ์หน้า `Report` | `{ "statusCode": 403, "message": "ไม่มีสิทธิ์ใช้งานส่วนนี้" }` |
| 500 | ระบบผิดพลาด | `{ "statusCode": 500, "message": "เกิดข้อผิดพลาดภายในระบบ" }` |

ตัวอย่าง 400 ของรายงาน 08:

```json
{
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": { "P_ServiceTitle": ["กรุณาระบุ P_ServiceTitle"] }
}
```

| key ใน `errors` | ข้อความ |
|---|---|
| `P_Start` | ปัญหาวันที่**ทุกแบบ** รวมถึง `p_Finish` ผิด (`กรุณาระบุ P_Start และ P_Finish`, `P_Start ต้องอยู่ในรูปแบบ …`, `P_Finish ต้องอยู่ในรูปแบบ …`, `P_Start ต้องไม่มากกว่า P_Finish`) |
| `P_Service` | `กรุณาระบุ P_Service` (07) |
| `P_ServiceTitle` 🆕 | `กรุณาระบุ P_ServiceTitle` (08) |
| `PageNumber` / `PageSize` | `PageNumber ต้องมากกว่าหรือเท่ากับ 1` / `PageSize ต้องอยู่ระหว่าง 1 ถึง 200` |

ข้อความเป็นภาษาไทย แสดงผู้ใช้ได้ วันที่ผิดหรือไม่ส่ง `p_Service` / `p_ServiceTitle` จะได้ error ทีละข้อ (ข้อแรกที่เจอ) ไม่ได้ครบทุกข้อในครั้งเดียว

---

## 6. TypeScript

เพิ่มจาก types ใน [report-api.md ข้อ 5.1](report-api.md#51-types):

```ts
// types/report.ts
export interface Report07Request extends ReportRequest { p_Service: string; }
/** ใหม่: id จาก GET /ListOfValues/GetServiceTitle (GUID มีขีด) */
export interface Report08Request extends ReportRequest { p_ServiceTitle: string; }

/** รายงาน 01, 07, 08 */
export interface ServiceRequestRow extends SrBase {
  /** ใหม่: หัวข้อเรื่อง ("" ไม่มีหัวข้อ, null เสมอในรายงาน 07) */
  title: string | null;
  /** ใหม่: ภูมิภาคของ aNumber ("" ไม่มี, null เสมอในรายงาน 07) */
  aRegion: string | null;
  createdUName: string | null;
  createrName: string | null;
  ownerUName: string | null;
  lastUpdatedUName: string | null;
  updateName: string | null;
  gender: string | null;
  remark: string | null;
}

export interface ReportMap {
  // …รายงาน 02–06 เหมือนเดิม
  "01": { req: ReportRequest;   row: ServiceRequestRow };
  "07": { req: Report07Request; row: ServiceRequestRow };
  "08": { req: Report08Request; row: ServiceRequestRow }; // ใหม่
}
```

ใช้กับ `fetchReport` เดิมได้เลย (URL เป็น `GetReport${no}`):

```ts
const titles = await loadLookup('GetServiceTitle'); // [{ id, serviceTitleText }]

const result = await fetchReport("08", {
  p_Start: "2026-07-01T00:00:00",
  p_Finish: "2026-12-31T23:59:59",
  p_ServiceTitle: selectedTitle.id, // ส่งตามที่ได้ ห้ามตัดขีด
  pageNumber: 1,
  pageSize: 50,
});
```

---

## 7. Export

- `ExportReport01` / `ExportReport07` ยังทำงานเหมือนเดิม คอลัมน์ในไฟล์**ยังไม่มี**หัวข้อเรื่องและภูมิภาค
- **ยังไม่มี `ExportReport08`** ถ้าหน้ารายงาน 08 มีปุ่ม export ให้ซ่อนไว้ก่อน

---

## 8. ทดสอบเร็ว ๆ

```bash
curl -X POST http://localhost:5018/Report/GetReport08 \
  -H "Content-Type: application/json" \
  -d '{"p_Start":"2026-07-01T00:00:00","p_Finish":"2026-12-31T23:59:59","p_ServiceTitle":"345AAC1D-96E2-F111-8E93-96F1F7A12F5E","pageNumber":1,"pageSize":5}'
```

ดูตัวอย่างเพิ่มใน `ContactTogetherApi.http` หรือ Swagger `http://localhost:5018/swagger`
