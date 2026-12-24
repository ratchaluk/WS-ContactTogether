# ประกาศ (Broadcast) สำหรับ Frontend

มี 2 ส่วน:

1. **หน้าผู้ดูแลระบบ เมนู "ประกาศ"** — ดู เพิ่ม แก้ไข ลบประกาศ (`TblBroadcast`) และเลือกกลุ่มที่เห็น (`TblBroadcastGroup`)
   ใช้ `GET/POST/PUT/DELETE /Admin/…Broadcast`
2. **แถบประกาศด้านบนของทุกหน้า** (ตัววิ่งใน `AppShell.tsx` ที่ตอนนี้เขียน "ค่า Aux ต่างๆ" / "โอนสายกลุ่มต่างๆ" ไว้ตายตัว)
   ใช้ `GET /ListOfValues/GetBroadcast` ที่คืนเฉพาะประกาศที่ผู้ใช้คนนั้นควรเห็นวันนี้ คลิกแล้วเปิด popup แสดงเนื้อหา

> อ้างอิงโค้ด: `Controllers/AdminController.cs`, `Controllers/ListOfValuesController.cs`, `Dtos/AdminBroadcastResponse.cs`,
> `Dtos/BroadcastResponse.cs`, `Dtos/CreateBroadcastRequest.cs`, `Dtos/UpdateBroadcastRequest.cs`
>
> **เพิ่มเมื่อ 9 ธ.ค. 2026** ต้อง restart backend ก่อน (ตัวเก่าตอบ 404)

## 1. ภาพรวม

URL จาก Next.js ขึ้นต้นด้วย `/api/backend/` ทุกตัว**ต้องใช้ token** (`proxy.ts` แนบให้)

| ทำอะไร | Method และ path | สำเร็จ |
|---|---|---|
| หน้า admin: ดูทั้งหมด | `GET Admin/GetBroadcast?isEnable=` | 200 `AdminBroadcast[]` รวมที่ปิดแล้ว ไม่แบ่งหน้า |
| หน้า admin: เพิ่ม | `POST Admin/AddBroadcast` | 201 `AdminBroadcast` |
| หน้า admin: แก้ไข / เปิดกลับ | `PUT Admin/UpdateBroadcast?id=` | 200 `AdminBroadcast` |
| หน้า admin: ลบ (ปิดใช้งาน) | `DELETE Admin/DeleteBroadcast?id=` | 200 `AdminBroadcast` |
| แถบประกาศ: ประกาศของฉันวันนี้ | `GET ListOfValues/GetBroadcast` | 200 `Broadcast[]` ไม่มีประกาศ = `[]` |

ข้อมูล ณ 9 ธ.ค. 2026: 21 แถว เปิดใช้งาน 2 แถว คือ "โอนสายกลุ่มต่างๆ" (ถึง 7 ส.ค. 2027) และ "ค่า Aux ต่างๆ"
ซึ่ง**หมดอายุไปแล้วเมื่อ 27 ก.ย. 2026** ไม่มีประกาศไหนกำหนดกลุ่ม ดังนั้นตอนนี้ `GetBroadcast` คืน "โอนสายกลุ่มต่างๆ" ตัวเดียว
ถ้าจะให้ "ค่า Aux ต่างๆ" ยังขึ้นในแถบ ให้ผู้ดูแลแก้ `dateExpire` ในหน้า admin ก่อน (ดูข้อ 6)

## 2. ข้อมูลที่ได้

### 2.1 `AdminBroadcast` (หน้า admin)

| Field | Type | ความหมาย |
|---|---|---|
| `id` | string | รหัส ใช้ใน `?id=` |
| `seq` | number \| null | ลำดับในแถบประกาศ เริ่มที่ 1 (เฉพาะตัวที่เปิดใช้งาน เรียง 1..n ไม่มีช่องว่าง) ตัวที่ปิดแล้วค้างเลขเดิมไว้ ไม่มีความหมาย |
| `titleTh` | string | หัวข้อ แสดงในแถบประกาศ |
| `titleEn` | string \| null | หัวข้ออังกฤษ ถ้าไม่ได้กรอก backend เก็บค่าเดียวกับ `titleTh` |
| `descriptionTh` | string | เนื้อหา **เป็น HTML** จาก rich-text editor แสดงใน popup |
| `descriptionEn` | string \| null | เนื้อหาอังกฤษ (HTML) ถ้าไม่ได้กรอก เก็บค่าเดียวกับ `descriptionTh` |
| `dateStart` | string `yyyy-MM-dd` | วันแรกที่แสดง |
| `dateExpire` | string `yyyy-MM-dd` \| null | วันสุดท้ายที่แสดง (**รวมวันนั้น**) `null` = ไม่มีวันหมดอายุ |
| `broadcastType` | string \| null | ข้อความอิสระจากระบบเดิม (ไม่เกิน 50) ไม่มีที่ไหนใช้ ไม่ต้องแสดงในฟอร์มก็ได้ |
| `remark` | string \| null | หมายเหตุ (ไม่เกิน 255) |
| `isEnable` | `'T'` \| `'F'` | `F` = ลบแล้ว ไม่แสดงในแถบประกาศ |
| `groups` | `{ id, name, isEnable }[]` | กลุ่มที่เห็นประกาศนี้ เรียงตามชื่อ **ว่าง = ทุกคนเห็น** `id` คือ `GroupId` (ข้อความ) `isEnable` คือสถานะของกลุ่ม |
| `updated` | string (เวลาไทย ไม่มี offset) | แก้ล่าสุด เช่น `2026-12-09T10:35:00` |

### 2.2 `Broadcast` (แถบประกาศ)

| Field | Type | ความหมาย |
|---|---|---|
| `id`, `seq`, `titleTh`, `titleEn`, `descriptionTh`, `descriptionEn`, `dateStart`, `dateExpire` | | เหมือนข้อ 2.1 |
| `isNew` | boolean | `true` ใน 4 วันแรก (วันเริ่ม + อีก 3 วัน) ระบบเดิมแสดงไอคอน "ใหม่" ข้างหัวข้อ |

> **`descriptionTh` / `descriptionEn` เป็น HTML ที่ผู้ดูแลพิมพ์** backend เก็บตามที่ส่งมา ไม่ได้กรอง
> ก่อนแสดงด้วย `dangerouslySetInnerHTML` **ต้องผ่าน DOMPurify ทุกครั้ง** (ดูข้อ 5.3) ข้อมูลเดิมมี `<p>`, `<div>`, `<span style>`,
> `<strong>`, `<br />`, `&nbsp;`

## 3. แต่ละ API

### 3.1 `GET /Admin/GetBroadcast?isEnable=`

- ไม่ส่ง `isEnable` = ทั้งหมด ส่ง `T` / `F` = กรอง
- เรียง: ตัวที่เปิดใช้งานตาม `seq` ก่อน แล้วตามด้วยตัวที่ปิดแล้ว แก้ล่าสุดก่อน
- ข้อมูลน้อย (ไม่กี่สิบแถว) จึงไม่แบ่งหน้า

```json
[
  {
    "id": "CE4C4A33BCFE414F9E3F8FF35256583E",
    "seq": 1,
    "titleTh": "โอนสายกลุ่มต่างๆ",
    "titleEn": "โอนสายกลุ่มต่างๆ",
    "descriptionTh": "<div>1201 กระทรวงมหาดไทย ...</div>",
    "descriptionEn": "<div>1201 กระทรวงมหาดไทย ...</div>",
    "dateStart": "2017-08-05",
    "dateExpire": "2027-08-07",
    "broadcastType": null,
    "remark": null,
    "isEnable": "T",
    "groups": [],
    "updated": "2017-08-08T13:00:38"
  }
]
```

### 3.2 `POST /Admin/AddBroadcast`

```json
{
  "seq": 1,
  "titleTh": "ปิดปรับปรุงระบบ",
  "titleEn": null,
  "descriptionTh": "<p>ปิดปรับปรุงระบบวันที่ <strong>20 ธ.ค.</strong> 22:00–24:00 น.</p>",
  "descriptionEn": null,
  "dateStart": "2026-12-15",
  "dateExpire": "2026-12-20",
  "remark": null,
  "groupIds": ["21", "22"]
}
```

| Field | บังคับ | กติกา |
|---|---|---|
| `titleTh` | ✓ | ไม่เกิน 250 |
| `descriptionTh` | ✓ | HTML ไม่เกิน 50,000 ตัวอักษร (กันรูปที่วางเป็น base64 ลงใน editor) |
| `dateStart` | ✓ | `yyyy-MM-dd` |
| `titleEn`, `descriptionEn` | | ไม่ส่ง / ว่าง = ใช้ภาษาไทย (เหมือนระบบเดิม) |
| `dateExpire` | | `yyyy-MM-dd` ไม่ก่อน `dateStart` ไม่ส่ง = ไม่มีวันหมดอายุ |
| `seq` | | ลำดับที่ต้องการ (1 ขึ้นไป) ไม่ส่ง หรือมากกว่าจำนวนที่มี = ต่อท้าย ตัวที่อยู่ตั้งแต่ลำดับนั้นเลื่อนลง 1 |
| `groupIds` | | `GroupId` เป็นข้อความ ไม่ส่ง / `[]` = ทุกคนเห็น ต้องเป็นกลุ่มที่ `/ListOfValues/GetEmployeeGroup` แสดง (เปิดใช้งาน อยู่ใต้กลุ่มหลักที่เปิด) |
| `broadcastType`, `remark` | | ไม่บังคับ |

ประกาศใหม่เปิดใช้งานเสมอ ตอบ 201 พร้อม `AdminBroadcast` ของตัวที่เพิ่ม

### 3.3 `PUT /Admin/UpdateBroadcast?id=`

body เหมือน `AddBroadcast` บวก `isEnable` (บังคับ `T`/`F`) **แทนที่ทุก field** ยกเว้น 4 ตัวที่ "ไม่ส่ง = คงเดิม":

| Field | ไม่ส่ง (`null`) | ส่งค่า |
|---|---|---|
| `seq` | คงลำดับเดิม | ย้ายไปลำดับนั้น ตัวอื่นขยับให้ |
| `groupIds` | คงกลุ่มเดิม | แทนที่ทั้งชุด `[]` = ทุกคนเห็น กลุ่มที่มีอยู่แล้วแม้ถูกปิดไปแล้วก็ส่งกลับมาได้ |
| `broadcastType`, `remark` | คงเดิม | `""` = ล้าง |

- `isEnable: "F"` = เหมือนลบ ประกาศออกจากลำดับ ตัวถัดไปเลื่อนขึ้น
- `isEnable: "T"` กับประกาศที่ปิดอยู่ = เปิดกลับ ไปต่อท้าย (หรือไปที่ `seq` ที่ส่ง)
- `dateExpire` ส่ง `null` = ไม่มีวันหมดอายุ (field นี้ถูกแทนที่ ไม่ใช่ "คงเดิม")

### 3.4 `DELETE /Admin/DeleteBroadcast?id=`

ปิดใช้งาน (`isEnable = F`) เหมือนระบบเดิม แถวยังอยู่ กลุ่มที่กำหนดไว้ยังอยู่ ตัวที่อยู่ถัดไปเลื่อนขึ้น
ลบตัวที่ปิดอยู่แล้วได้ 200 เหมือนเดิม เปิดกลับด้วย `UpdateBroadcast` (`isEnable: "T"`)

### 3.5 ลำดับ (`seq`)

backend เรียงเลขของ**ตัวที่เปิดใช้งาน**ใหม่เป็น 1, 2, 3, … ทุกครั้งที่เพิ่ม แก้ หรือลบ (แบบเดียวกับระบบเดิม)
ดังนั้น**เลขของประกาศอื่นเปลี่ยนได้** หลังบันทึกให้โหลด `GetBroadcast` ใหม่ทั้งรายการ อย่าแก้แค่แถวเดียวในตาราง

drop-down "ลำดับ" ในฟอร์ม: เพิ่มใหม่ = 1 ถึง (จำนวนที่เปิดอยู่ + 1) ค่าเริ่มต้นคือตัวสุดท้าย, แก้ไข = 1 ถึงจำนวนที่เปิดอยู่

### 3.6 `GET /ListOfValues/GetBroadcast` (แถบประกาศ)

คืนประกาศที่**ผู้เรียก**ควรเห็นตอนนี้ เรียงตาม `seq` เงื่อนไขทั้งหมด:

1. เปิดใช้งาน (`isEnable = T`)
2. วันนี้อยู่ระหว่าง `dateStart` ถึง `dateExpire` **รวมทั้งสองวัน** (ไม่มี `dateExpire` = ไม่หมด)
   ระบบเดิมหยุดแสดงตั้งแต่ต้นวัน `dateExpire` ที่นี่แสดงถึงสิ้นวันนั้น
3. ไม่ได้กำหนดกลุ่ม หรือผู้เรียกอยู่ในกลุ่มที่กำหนดอย่างน้อย 1 กลุ่ม (เทียบกลุ่มตรงตัว เหมือนระบบเดิม:
   ประกาศของกลุ่มหลักไม่แสดงให้สมาชิกของกลุ่มย่อย)

ระบบเดิมให้ผู้ที่มีสิทธิ์ admin ของหน้า Broadcast เห็นทุกประกาศในแถบโดยไม่สนกลุ่ม ที่นี่ยังไม่ทำ
(แถบประกาศไม่ได้ดู flag `isAdmin` ใน `TblRolePage`) ผู้ดูแลดูทั้งหมดได้ที่หน้า admin

```json
[
  {
    "id": "CE4C4A33BCFE414F9E3F8FF35256583E",
    "seq": 1,
    "titleTh": "โอนสายกลุ่มต่างๆ",
    "titleEn": "โอนสายกลุ่มต่างๆ",
    "descriptionTh": "<div>1201 กระทรวงมหาดไทย ...</div>",
    "descriptionEn": "<div>1201 กระทรวงมหาดไทย ...</div>",
    "dateStart": "2017-08-05",
    "dateExpire": "2027-08-07",
    "isNew": false
  }
]
```

## 4. Error

| HTTP | เมื่อไร | Body |
|---|---|---|
| 400 | ข้อมูลผิด: `errors.TitleTh` / `errors.TitleEn` / `errors.DescriptionTh` / `errors.DescriptionEn` / `errors.DateStart` / `errors.DateExpire` (ก่อน `dateStart`) / `errors.Seq` / `errors.Remark` / `errors.BroadcastType` / `errors.IsEnable` / `errors.GroupIds` (ไม่ใช่ตัวเลข หรือไม่ใช่กลุ่มที่เปิดอยู่) / `errors.isEnable` (query ของ `GetBroadcast`) / `errors.id` (ไม่ส่ง `id`) / วันที่ผิดรูปหรือ JSON ผิดรูป (`errors["$.dateStart"]` ฯลฯ) | ProblemDetails |
| 401 | ไม่มี token, หมดอายุ หรือ logout แล้ว | ว่าง |
| 403 | บทบาทไม่มีสิทธิ์หน้า `Broadcast` (`ListOfValues/GetBroadcast` ไม่ต้อง) เมื่อเปิด `Permissions:Enforce` ([Permission.md](Permission.md)) | `{ "statusCode": 403, "message": "ไม่มีสิทธิ์ใช้งานส่วนนี้" }` |
| 404 | ไม่มีประกาศ id นี้ (`UpdateBroadcast` / `DeleteBroadcast`) | `{ statusCode, message: "ไม่พบข้อมูลประกาศ" }` |
| 500 | ข้อผิดพลาดฝั่ง server | อย่าพึ่งรูปแบบ |

ข้อความ 404 เป็นภาษาไทย แสดงให้ผู้ใช้ได้เลย ไม่มี 409 (ประกาศไม่มีลูก ปิดได้เสมอ)

## 5. โค้ดตัวอย่าง

### 5.1 Type และการเรียก (หน้า admin)

```ts
export type TF = 'T' | 'F';

export interface BroadcastGroupItem {
  id: string;
  name: string;
  isEnable: TF;
}

export interface AdminBroadcast {
  id: string;
  seq: number | null;
  titleTh: string;
  titleEn: string | null;
  descriptionTh: string; // HTML
  descriptionEn: string | null; // HTML
  dateStart: string; // yyyy-MM-dd
  dateExpire: string | null; // yyyy-MM-dd, null = ไม่หมดอายุ
  broadcastType: string | null;
  remark: string | null;
  isEnable: TF;
  groups: BroadcastGroupItem[]; // [] = ทุกคน
  updated: string;
}

export type BroadcastBody = {
  seq?: number | null;
  titleTh: string;
  titleEn?: string | null;
  descriptionTh: string;
  descriptionEn?: string | null;
  dateStart: string;
  dateExpire?: string | null;
  broadcastType?: string | null;
  remark?: string | null;
  groupIds?: string[] | null;
};

async function call<T>(method: string, path: string, body?: unknown): Promise<T> {
  const res = await fetch(`/api/backend/${path}`, {
    method,
    cache: 'no-store',
    headers: body ? { 'Content-Type': 'application/json' } : undefined,
    body: body ? JSON.stringify(body) : undefined
  });
  if (res.ok) return res.json();
  const err = await res.json().catch(() => null);
  throw new Error(err?.message ?? 'ทำรายการไม่สำเร็จ'); // 404 มี message ไทย, 400 ดู err.errors
}

export const getAdminBroadcasts = (isEnable?: TF) =>
  call<AdminBroadcast[]>('GET', `Admin/GetBroadcast${isEnable ? `?isEnable=${isEnable}` : ''}`);
export const addBroadcast = (b: BroadcastBody) => call<AdminBroadcast>('POST', 'Admin/AddBroadcast', b);
export const updateBroadcast = (id: string, b: BroadcastBody & { isEnable: TF }) =>
  call<AdminBroadcast>('PUT', `Admin/UpdateBroadcast?id=${encodeURIComponent(id)}`, b);
export const deleteBroadcast = (id: string) =>
  call<AdminBroadcast>('DELETE', `Admin/DeleteBroadcast?id=${encodeURIComponent(id)}`);
```

### 5.2 ฟอร์มในหน้า admin

| ช่อง | Component | หมายเหตุ |
|---|---|---|
| ลำดับ | Select 1..n | ดูข้อ 3.5 |
| หัวข้อ (ไทย) / (อังกฤษ) | TextField | อังกฤษเว้นว่างได้ |
| เนื้อหา (ไทย) / (อังกฤษ) | rich-text editor ที่ให้ HTML (เช่น Tiptap หรือ React Quill) | ระบบเดิมใช้ CKEditor ข้อมูลเดิมเปิดใน editor ใหม่ได้เพราะเป็น HTML ธรรมดา |
| วันเริ่ม / วันหมดอายุ | DatePicker ส่ง `format('YYYY-MM-DD')` | วันหมดอายุเว้นว่างได้ ห้ามก่อนวันเริ่ม |
| กลุ่มที่เห็น | Autocomplete หลายตัว จาก `/ListOfValues/GetEmployeeGroup` ([GetEmployeeGroup.md](GetEmployeeGroup.md)) | ว่าง = ทุกคน ตอนแก้ไขให้เติมจาก `groups` (ตัวที่ `isEnable: 'F'` แสดงเป็น chip สีเทา ส่งกลับได้) |
| หมายเหตุ | TextField | ไม่บังคับ |

ตารางในหน้า admin: คอลัมน์ ลำดับ / หัวข้อ / ช่วงวันที่ / กลุ่ม (ว่าง = "ทุกคน") / สถานะ
คำนวณสถานะจากวันที่เองได้: `isEnable = F` → "ลบแล้ว", ยังไม่ถึง `dateStart` → "รอแสดง",
เลย `dateExpire` → "หมดอายุ", นอกนั้น → "กำลังแสดง"

### 5.3 แถบประกาศใน `AppShell.tsx`

แทน `marqueeItems` ที่เขียนไว้ตายตัวด้วยข้อมูลจาก `GetBroadcast` คลิกหัวข้อแล้วเปิด Dialog แสดง `descriptionTh` ที่กรองแล้ว
(ปุ่มเดิม "ค่า Aux ต่างๆ" / "โอนสายกลุ่มต่างๆ" ที่เปิด dialog เฉพาะ จะกลายเป็นประกาศธรรมดาที่ผู้ดูแลแก้เนื้อหาเองได้)

```bash
npm i dompurify
```

```tsx
'use client';
import DOMPurify from 'dompurify';
import { useCallback, useEffect, useState } from 'react';

export interface Broadcast {
  id: string;
  seq: number | null;
  titleTh: string;
  titleEn: string | null;
  descriptionTh: string;
  descriptionEn: string | null;
  dateStart: string;
  dateExpire: string | null;
  isNew: boolean;
}

// โหลดใหม่ทุก 5 นาที และเมื่อกลับมาที่แท็บ ประกาศที่เพิ่ง/หมดอายุจะขึ้น/หายเองโดยไม่ต้อง refresh หน้า
export function useBroadcasts() {
  const [items, setItems] = useState<Broadcast[]>([]);
  const reload = useCallback(async () => {
    const res = await fetch('/api/backend/ListOfValues/GetBroadcast', { cache: 'no-store' }).catch(() => null);
    if (res?.ok) setItems(await res.json()); // พลาดครั้งไหนคงรายการเดิมไว้
  }, []);

  useEffect(() => {
    reload();
    const timer = setInterval(reload, 5 * 60_000);
    const onFocus = () => document.visibilityState === 'visible' && reload();
    document.addEventListener('visibilitychange', onFocus);
    return () => {
      clearInterval(timer);
      document.removeEventListener('visibilitychange', onFocus);
    };
  }, [reload]);

  return { items, reload };
}

export function BroadcastBody({ html }: { html: string }) {
  // กรอง <script>, onerror=, javascript: ฯลฯ ออก เก็บ style ไว้เพราะข้อมูลเดิมใช้ font-size / color
  const clean = DOMPurify.sanitize(html, { USE_PROFILES: { html: true } });
  return <div dangerouslySetInnerHTML={{ __html: clean }} />;
}
```

ไม่มีประกาศ (`items` ว่าง) ให้ซ่อนแถบวิ่ง ใช้ `isNew` แสดง chip "ใหม่" ข้างหัวข้อ
ภาษาอังกฤษ (`titleEn` / `descriptionEn`) ใช้เมื่อผู้ใช้ตั้ง `lang = E`

หลังบันทึกในหน้า admin ให้เรียก `reload()` ของแถบ (เช่นส่งผ่าน context) ผู้ดูแลจะเห็นทันที
ผู้ใช้คนอื่นจะเห็นในรอบโหลดถัดไป (ไม่เกิน 5 นาที)

## 6. ทดสอบ

### 6.1 REST Client / curl

ตัวอย่างพร้อมใช้อยู่ใน `ContactTogetherApi.http` ของ backend (หัวข้อ "Broadcast management") หรือ:

```bash
TOKEN=...   # จาก POST /Auth/login
API=http://localhost:5018

# ดูทั้งหมด / เฉพาะที่เปิด / ประกาศของฉันวันนี้
curl -H "Authorization: Bearer $TOKEN" "$API/Admin/GetBroadcast"
curl -H "Authorization: Bearer $TOKEN" "$API/Admin/GetBroadcast?isEnable=T"
curl -H "Authorization: Bearer $TOKEN" "$API/ListOfValues/GetBroadcast"

# เพิ่ม (ทุกคนเห็น ลำดับ 1)
curl -X POST -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" "$API/Admin/AddBroadcast" \
  -d '{"seq":1,"titleTh":"ทดสอบประกาศ","descriptionTh":"<p>ทดสอบ <strong>ระบบ</strong></p>","dateStart":"2026-12-09","dateExpire":"2026-12-31"}'

# แก้ไข: เฉพาะกลุ่ม 21 ย้ายไปท้าย (seq ใหญ่เกินจำนวน = ต่อท้าย)
curl -X PUT -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" "$API/Admin/UpdateBroadcast?id=<id>" \
  -d '{"seq":99,"titleTh":"ทดสอบประกาศ","descriptionTh":"<p>ทดสอบ</p>","dateStart":"2026-12-09","dateExpire":"2026-12-31","isEnable":"T","groupIds":["21"]}'

# ลบ
curl -X DELETE -H "Authorization: Bearer $TOKEN" "$API/Admin/DeleteBroadcast?id=<id>"
```

### 6.2 ลำดับทดสอบที่แนะนำ

ใช้ประกาศทดสอบที่เพิ่มเอง อย่าแก้ "โอนสายกลุ่มต่างๆ" ซึ่งผู้ใช้จริงเห็นอยู่

| # | ทำ | ผลที่ควรได้ |
|---|---|---|
| 1 | `GET Admin/GetBroadcast` | 200 21 แถว 2 แถวแรก `isEnable: "T"` (`seq` 1 และ 3 ตามข้อมูลเดิม) |
| 2 | `GET Admin/GetBroadcast?isEnable=X` | 400 `errors.isEnable` |
| 3 | `GET ListOfValues/GetBroadcast` | 200 1 แถว "โอนสายกลุ่มต่างๆ" |
| 4 | `AddBroadcast` แบบ 6.1 (`seq: 1`, วันนี้ถึงสิ้นเดือน) | 201 `seq: 1` `groups: []` `titleEn` = `titleTh` |
| 5 | `GET Admin/GetBroadcast?isEnable=T` | ตัวใหม่ `seq` 1, "โอนสายกลุ่มต่างๆ" 2, "ค่า Aux ต่างๆ" 3 (เรียงเลขใหม่หมด) |
| 6 | `GET ListOfValues/GetBroadcast` | 2 แถว ตัวใหม่ก่อน `isNew: true` |
| 7 | `UpdateBroadcast` แบบ 6.1 (`groupIds: ["21"]`, `seq: 99`) ด้วยผู้ใช้ที่**ไม่อยู่**กลุ่ม 21 | 200 `seq: 3` `groups: [{ id: "21", … }]`; `ListOfValues/GetBroadcast` ของผู้ใช้นี้ไม่มีตัวทดสอบ |
| 8 | login ผู้ใช้ที่อยู่กลุ่ม 21 แล้ว `ListOfValues/GetBroadcast` | เห็นตัวทดสอบ |
| 9 | `UpdateBroadcast` ส่ง `groupIds: []` | `groups: []` ทุกคนเห็นอีกครั้ง |
| 10 | `UpdateBroadcast` ไม่ส่ง `seq` และ `groupIds` | ลำดับและกลุ่มคงเดิม |
| 11 | `UpdateBroadcast` `dateStart` วันพรุ่งนี้ | หายจาก `ListOfValues/GetBroadcast` แต่ยังอยู่ใน `Admin/GetBroadcast` |
| 12 | `AddBroadcast` `dateExpire` ก่อน `dateStart` | 400 `errors.DateExpire` |
| 13 | `AddBroadcast` `groupIds: ["abc"]` / `["999999"]` | 400 `errors.GroupIds` |
| 14 | `AddBroadcast` ไม่ส่ง `titleTh` หรือ `dateStart` / `dateStart: "09/12/2026"` | 400 |
| 15 | `DeleteBroadcast` ตัวทดสอบ | 200 `isEnable: "F"`; ตัวอื่นที่เปิดอยู่กลับเป็น `seq` 1, 2 |
| 16 | `UpdateBroadcast` / `DeleteBroadcast` `id=nope` | 404 "ไม่พบข้อมูลประกาศ" |
| 17 | ไม่ส่ง token | 401 ทุกตัว |

## 7. หน้า admin: ทำหน้าแยก ไม่ใช้ `MasterManager`

field ของประกาศไม่เข้ากับ `MasterManager` (`lib/admin/spec.ts`) ที่ออกแบบสำหรับ `nameTh` / `nameEn` / `isDefault` / ต้นไม้ `refId`:
ประกาศมีเนื้อหา HTML วันเริ่ม-หมดอายุ ลำดับ และกลุ่มหลายตัว จึงแนะนำให้ทำหน้าแยกแบบ `GroupManager`
แล้วเปลี่ยนเมนู `broadcast` ใน `app/(portal)/admin/_data/master-data.ts` (ตอนนี้เป็น `crud('ประกาศ')` placeholder) ไปที่หน้านั้น
