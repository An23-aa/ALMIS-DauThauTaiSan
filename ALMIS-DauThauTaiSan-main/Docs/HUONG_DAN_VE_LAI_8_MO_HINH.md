# HƯỚNG DẪN TỰ VẼ LẠI ĐẦY ĐỦ 8 MÔ HÌNH ALMIS (STARUML & DRAW.IO)

> **File nguồn StarUML dựng sẵn (Mở & Sửa trực tiếp):**
> - Project StarUML trọn bộ 8 sơ đồ: `Docs/ALMIS_SoDo_StarUML.mdj` *(chỉ cần mở bằng **StarUML** là có đủ cả 8 mô hình: `01_Context_DFD`, `02_BPMN_QuyTrinh_ALMIS`, `03_Flowchart_TraGia_DongThoi`, `04_ERD_8Bang_3NF`, `05_UseCase_Model`, `06_Class_Diagram_3Tang`, `07_Sequence_TraGia_SignalR`, `08_Deployment_Architecture`)*
> - Ảnh xuất trực tiếp từ StarUML: `Docs/HinhAnh_StarUML/*.png`
> - Ảnh sơ đồ minh họa màu đang nhúng trong Word: `Docs/HinhAnh_ALMIS/` (`BaoCaoDoAn_ALMIS_HoanThien.docx`). Nếu bạn muốn tự vẽ lại từng hình hoặc tùy chỉnh trên **Draw.io**, dùng hướng dẫn chi tiết bên dưới.

**Mẹo cực nhanh cho Draw.io:**
1. Mở [app.diagrams.net](https://app.diagrams.net/)
2. Chọn **`Arrange` → `Insert` → `Advanced` → `Mermaid...`** (hoặc `Sắp xếp → Chèn → Nâng cao → Mermaid`)
3. Dán đoạn code trong khối tương ứng bên dưới → bấm **Insert** → Draw.io sẽ tự dựng toàn bộ khối + mũi tên để bạn kéo chỉnh màu sắc & xuất PNG/PDF!

---

## 1. Hình 1.1 – Sơ đồ ngữ cảnh hệ thống (Context Diagram)
- **Ảnh mẫu:** `fig_1_1_context.png`
- **Công cụ khuyên dùng:** Draw.io (copy code Mermaid `flowchart LR` bên dưới, hoặc dùng hình tròn DFD Level 0 ở giữa và 4 hình chữ nhật 4 góc).
- **Thành phần bắt buộc (4 tác nhân + luồng đi & luồng phản hồi):**
  - Trung tâm: `0 - HỆ THỐNG ALMIS (Đấu Giá Thanh Lý Tài Sản & Đánh Giá Tín Nhiệm Đối Tác)`
  - 4 tác nhân: **Cán bộ / Phòng ban đề xuất**, **Ban Giám đốc / Hội đồng thẩm định**, **Đối tác thu mua (Bên đấu giá)**, **Hệ thống tự động (Background Timer)**.

```mermaid
flowchart LR
    CB["Cán bộ / Phòng ban đề xuất"]
    HD["Ban Giám đốc / Hội đồng thẩm định"]
    DT["Đối tác thu mua (Bên đấu giá)"]
    SYS_AUTO["Hệ thống tự động (Background Timer)"]
    ALMIS(("0. HỆ THỐNG ALMIS\nQuản Lý Đấu Giá Thanh Lý\n& Tín Nhiệm Đối Tác"))

    CB -->|"Hồ sơ tài sản (ảnh, video, VAT/cà vẹt), biên bản giao"| ALMIS
    ALMIS -.->|"Thông báo duyệt/từ chối, TT người thắng/hạng 2"| CB

    HD -->|"Quyết định mở sàn, duyệt phụ lục 3 bước, chấm sao"| ALMIS
    ALMIS -.->|"Hồ sơ chờ duyệt, phụ lục giảm giá, chứng từ khiếu nại"| HD

    DT -->|"Lệnh PlaceBid, nghiệm thu, đồng thuận phụ lục, khiếu nại"| ALMIS
    ALMIS -.->|"ReceiveNewBid (<300ms), Hợp đồng ĐT, điểm ⭐"| DT

    SYS_AUTO -->|"Tự đóng phiên hết giờ (5s), mở tái đấu giá"| ALMIS
    ALMIS -.->|"Sự kiện chốt kết quả & nhật ký kiểm toán"| SYS_AUTO
```

---

## 2. Hình 1.2 – Sơ đồ quy trình nghiệp vụ chuẩn BPMN 2.0 (4 Swimlanes)
- **Ảnh mẫu:** `fig_1_2_bpmn.png`
- **Công cụ khuyên dùng:** Draw.io (bật bảng shape **`BPMN 2.0`** ở thanh trái, chọn **Pool / Horizontal Swimlanes** gồm 4 Lane).
- **Cấu trúc 4 Swimlanes (từ trên xuống dưới):**
  1. **Lane 1 – Cán bộ phòng ban đề xuất:**
     - `Start Event` (Vòng tròn xanh) → Task `1. Lập hồ sơ thanh lý (Ảnh, Video, VAT/Cà vẹt)`
     - Nhánh tái đấu: Task `5b. Mở đấu giá lại vòng mới (LanDauGia++)`
     - Hậu đấu giá: Task `7. Tải Biên bản bàn giao & Hợp đồng đã ký scan` → Task `8b. Đề xuất phụ lục giá hoặc gửi khiếu nại`
  2. **Lane 2 – Ban Giám đốc / Hội đồng:**
     - Task `2. Thẩm định chứng từ trong kho kín PrivateDocs` → Gateway `<X> Đạt?` → (Không) `End Event Từ chối`; (Đạt) sang Lane 3 mở sàn
     - Hậu đấu giá: Task `9. Duyệt phụ lục giảm giá, đôn hạng 2 / Phân xử sao` → Gateway `<X> Hợp lệ?` → `End Event Hoàn tất (+1⭐)` hoặc `End Event Phạt -2⭐ / Hủy 0⭐`
  3. **Lane 3 – Hệ thống ALMIS (Web • SQL):**
     - Task `3. Mở sàn & Đếm ngược (Khóa đồng thời SQL)` → `Intermediate Timer Event (Hết giờ)` → Gateway `<X> Có lượt đặt?`
     - Nếu `0 lượt`: Mũi tên về Lane 1 mở khóa `CO_THE_DAU_LAI` đấu vòng 2
     - Nếu `Có lượt`: Task `6. Chốt người thắng & Sinh Hợp đồng (KetQuaDauGia)`
  4. **Lane 4 – Đối tác thu mua:**
     - Task `4. Đặt giá trực tuyến SignalR (+45s Anti-Sniping)`
     - Task `8a. Ký HĐ, chuyển khoản & Xác nhận nghiệm thu` → Task `8b. Đồng thuận phụ lục hoặc Gửi khiếu nại lỗi`

---

## 3. Hình 1.3 – Lưu đồ thuật toán đặt giá đồng thời (Flowchart)
- **Ảnh mẫu:** `fig_1_3_flowchart.png`
- **Công cụ khuyên dùng:** Draw.io (copy code Mermaid `flowchart TD` bên dưới).

```mermaid
flowchart TD
    START(["BẮT ĐẦU: Đối tác gửi PlaceBid(maPhien, giaDau)"])
    TX["Mở SQL Transaction (IsolationLevel.ReadCommitted)\nKhóa hàng: SELECT * FROM PhienDauGia WITH (UPDLOCK, ROWLOCK)"]
    D1{"Phiên hết giờ\n(UtcNow >= KetThuc)?"}
    ERR1["Rollback đặt giá\nGọi Finalizer chốt phiên -> ReceiveBidError"]
    D2{"Chưa khóa, không phải\nbên bán & Đủ điểm ⭐?"}
    ERR2["Rollback Transaction\nGửi ReceiveBidError (Bị khóa / thiếu sao / tự mua)"]
    D3{"Đang dẫn đầu OR\ngiaDau < GiaToiThieu?"}
    ERR3["Rollback Transaction (Ngăn đè giá!)\nGửi ReceiveBidError kèm giá mới nhất"]
    UPD["Đổi lượt cũ -> BI_VUOT_GIA; Thêm LuotDauGia mới\nCập nhật GiaHienTai, MaNguoiThangCuoc, TongLuotDau++"]
    D4{"Còn <= 30s &\nSoLanGiaHan < 10?"}
    EXT["Cộng +45 giây vào ThoiDiemKetThuc\nSoLanGiaHan++, daGiaHan = true"]
    COM["SaveChangesAsync() + COMMIT TRANSACTION"]
    END(["Phát SignalR ReceiveNewBid (ẩn danh) -> KẾT THÚC"])

    START --> TX --> D1
    D1 -->|"Đúng"| ERR1
    D1 -->|"Chưa"| D2
    D2 -->|"Sai"| ERR2
    D2 -->|"Hợp lệ"| D3
    D3 -->|"Đúng"| ERR3
    D3 -->|"Không"| UPD --> D4
    D4 -->|"Đúng (Anti-Sniping)"| EXT --> COM
    D4 -->|"Không"| COM
    COM --> END
```

---

## 4. Hình 2.1 – Sơ đồ quan hệ thực thể chuẩn 3NF (ERD 8 bảng)
- **Ảnh mẫu:** `fig_2_1_erd.png`
- **Công cụ khuyên dùng:** Draw.io (copy `erDiagram` bên dưới) hoặc StarUML (`ER Diagram`).

```mermaid
erDiagram
    NguoiDung ||--|| TinNhiemNguoiDung : "1-1 So huu ho so sao"
    NguoiDung ||--o{ LichSuTinNhiem : "1-N Bien dong sao"
    NguoiDung ||--o{ TaiSanThanhLy : "1-N De xuat"
    TaiSanThanhLy ||--o{ PhienDauGia : "1-N To chuc cac vong dau (LanDauGia)"
    PhienDauGia ||--|| KetQuaDauGia : "1-1 Chot HD & Phu luc 3 buoc"
    PhienDauGia ||--o{ LuotDauGia : "1-N Lich su dat gia"
    PhienDauGia ||--|| MinhChungGiaoNhan : "1-1 Bien ban & Khieu nai"
    PhienDauGia ||--o{ LichSuTinNhiem : "1-N Audit Log phien"

    NguoiDung {
        bigint MaNguoiDung PK
        nvarchar Email UK
        nvarchar MatKhauMaHoa
        nvarchar HoVaTen
        nvarchar SoDienThoai
        nvarchar SoCCCD
        nvarchar VaiTro
        bit DaXacThucEmail
        bit IsBlocked
    }
    TinNhiemNguoiDung {
        bigint MaTinNhiem PK
        bigint MaNguoiDung FK
        int DiemTinNhiem
        int SoDonThanhCong
        int SoLanBungKeo
        bit IsBlacklisted
    }
    LichSuTinNhiem {
        bigint MaLichSu PK
        bigint MaNguoiDung FK
        bigint MaPhien FK
        bigint MaNguoiDuyet FK
        int DiemCu
        int DiemMoi
        int ChenhLech
        nvarchar LoaiBienDong
        nvarchar LyDo
    }
    TaiSanThanhLy {
        bigint MaTaiSan PK
        bigint MaNguoiDeXuat FK
        nvarchar TenTaiSan
        nvarchar DanhMuc
        nvarchar HoSoPhapLy
        nvarchar DanhSachHinhAnh
        nvarchar DanhSachVideo
        nvarchar TrangThaiTaiSan
    }
    PhienDauGia {
        bigint MaPhien PK
        bigint MaTaiSan FK
        bigint MaPhienGoc FK
        int LanDauGia
        bigint MaNguoiBan FK
        bigint MaNguoiThangCuoc FK
        decimal GiaKhoiDiem
        decimal BuocGiaToiThieu
        decimal GiaHienTai
        datetime2 ThoiDiemBatDau
        datetime2 ThoiDiemKetThuc
        int SoLanGiaHan
        nvarchar TrangThaiKiemDuyet
        nvarchar TrangThai
        timestamp RowVersion
    }
    KetQuaDauGia {
        bigint MaKetQua PK
        bigint MaPhien FK
        bigint MaNguoiTrungThau FK
        decimal GiaChot
        int ThuTuUuTien
        nvarchar MaHopDongNoiBo
        bit DaXacNhanThanhToan
        decimal GiaThucTeThanhToan
        nvarchar TrangThaiDieuChinhGia
        nvarchar AnhPhuLucDieuChinh
    }
    LuotDauGia {
        bigint MaLuotDau PK
        bigint MaPhien FK
        bigint MaNguoiDau FK
        decimal GiaDau
        nvarchar DiaChiIP
        datetime2 ThoiDiemDau
        nvarchar TrangThai
    }
    MinhChungGiaoNhan {
        bigint MaMinhChung PK
        bigint MaPhien FK
        nvarchar MaVanDon
        nvarchar AnhPhieuGuiHang
        nvarchar AnhNhanHang
        nvarchar AnhHopDongKy
        nvarchar VaiTroNguoiKhieuNai
        nvarchar AnhMinhChungKhieuNai
        nvarchar TrangThaiAdminDuyet
    }
```

---

## 5. Hình 3.1 – Sơ đồ Use Case tổng quát (Đầy đủ quy trình & hậu đấu giá)
- **Ảnh mẫu:** `fig_3_1_usecase.png`
- **Công cụ khuyên dùng:** **StarUML** (`UML Use Case Diagram`) — dễ vẽ Actor người que và đường `«include»` / `«extend»` nhất.
- **Chi tiết các thành phần cần kéo vào StarUML:**
  - **4 Actors:**
    1. `Cán bộ phòng ban` *(bên trái trên)*
    2. `Đối tác thu mua` *(bên trái dưới)*
    3. `Ban Giám đốc / Hội đồng` *(bên phải trên)*
    4. `Hệ thống tự động (Timer)` *(bên phải dưới)*
  - **12 Use Cases trong khung `Hệ thống Đấu giá Thanh lý Tài sản & Đánh giá Tín nhiệm ALMIS`:**
    - `UC-00: Đăng ký / Đăng nhập / OTP` ← (`Cán bộ`, `Đối tác`)
    - `UC-01: Lập đề xuất & Tải đa tệp (PrivateDocs)` ← (`Cán bộ`)
    - `UC-02: Mở đấu giá lại vòng mới (ReAuction)` ← (`Cán bộ`)
    - `UC-03: Thẩm duyệt & Mở sàn đấu giá` ← (`Ban Giám đốc / HĐ`)
    - `UC-04: Phân quyền Email & Khóa nick` ← (`Ban Giám đốc / HĐ`)
    - `UC-05: Tham gia trả giá SignalR (+45s)` ← (`Đối tác`, `Hệ thống tự động`)
    - `UC-06: Tự chốt phiên hết giờ` ← (`Hệ thống tự động`)
    - `UC-07: Xem Hợp đồng & Thanh toán B2B` ← (`Cán bộ`, `Đối tác`)
    - `UC-08: Đề xuất & Đồng thuận Phụ lục giá` ← (`Cán bộ`, `Đối tác`) — có mũi tên nét đứt **`«include»`** tới `UC-09`
    - `UC-09: Phê duyệt Phụ lục giảm giá (Chống thông đồng)` ← (`Ban Giám đốc / HĐ`)
    - `UC-10: Bàn giao, Nghiệm thu & Khiếu nại 2 chiều` ← (`Cán bộ`, `Đối tác`) — có mũi tên nét đứt **`«extend»`** tới `UC-11`
    - `UC-11: Đôn hạng 2 (Runner-up) & Chốt sao (+1 / -2 / 0⭐)` ← (`Ban Giám đốc / HĐ`)

---

## 6. Hình 3.2 – Biểu đồ lớp phân tầng (Class Diagram)
- **Ảnh mẫu:** `fig_3_2_class.png`
- **Công cụ khuyên dùng:** **StarUML** (`UML Class Diagram`, tạo **3 Package** riêng biệt để KHÔNG trộn Entity với Controller/Hub) hoặc Draw.io (dán code Mermaid bên dưới).

```mermaid
classDiagram
    namespace Domain_Entities_3NF {
        class NguoiDung {
            +long MaNguoiDung
            +string Email
            +string VaiTro
            +bool DaXacThucEmail
            +bool IsBlocked
        }
        class TinNhiemNguoiDung {
            +long MaTinNhiem
            +long MaNguoiDung
            +int DiemTinNhiem
            +int SoDonThanhCong
            +int SoLanBungKeo
            +bool IsBlacklisted
        }
        class LichSuTinNhiem {
            +long MaLichSu
            +long MaNguoiDung
            +long? MaPhien
            +long? MaNguoiDuyet
            +int DiemCu
            +int DiemMoi
            +int ChenhLech
            +string LoaiBienDong
        }
        class TaiSanThanhLy {
            +long MaTaiSan
            +string TenTaiSan
            +string HoSoPhapLy
            +string TrangThaiTaiSan
            +ParseMediaList() List~string~
        }
        class PhienDauGia {
            +long MaPhien
            +long MaTaiSan
            +long? MaPhienGoc
            +int LanDauGia
            +decimal GiaKhoiDiem
            +decimal GiaHienTai
            +int SoLanGiaHan
            +byte[] RowVersion
        }
        class KetQuaDauGia {
            +long MaKetQua
            +long MaPhien
            +decimal GiaChot
            +int ThuTuUuTien
            +string MaHopDongNoiBo
            +decimal? GiaThucTeThanhToan
            +string TrangThaiDieuChinhGia
        }
        class LuotDauGia {
            +long MaLuotDau
            +long MaPhien
            +long MaNguoiDau
            +decimal GiaDau
            +string TrangThai
        }
        class MinhChungGiaoNhan {
            +long MaMinhChung
            +long MaPhien
            +string AnhPhieuGuiHang
            +string AnhHopDongKy
            +string VaiTroNguoiKhieuNai
            +string TrangThaiAdminDuyet
        }
    }

    namespace Services_And_Hub {
        class AuctionHub {
            +JoinAuction(maPhien)
            +PlaceBid(maPhien, giaDau)
            +SendChatMessage(maPhien, msg)
        }
        class AuctionLifecycleService {
            +ExecuteAsync()
        }
        class AuctionFinalizerService {
            +FinalizeAllExpiredAsync()
            +FinalizeSessionIfExpiredAsync(id)
        }
        class EscrowDbContext
    }

    namespace Controllers_Layer {
        class AuctionController {
            +Create()
            +ReAuction()
            +LegalDocument()
            +AdminApproveAuction()
            +ActivateRunnerUp()
            +ProposePriceAdjustment()
            +RespondPriceAdjustment()
            +AdminApprovePriceAdjustment()
            +AdminApproveDelivery()
        }
        class AccountController {
            +Register()
            +VerifyEmail()
            +Login()
        }
        class ChatController {
            +Index()
            +AskAi()
        }
    }

    AuctionLifecycleService ..> AuctionFinalizerService
    AuctionHub ..> EscrowDbContext
    AuctionHub ..> AuctionFinalizerService
    AuctionController ..> EscrowDbContext
    AuctionController ..> AuctionFinalizerService
    EscrowDbContext ..> Domain_Entities_3NF
```

---

## 7. Hình 3.3 – Biểu đồ tuần tự quy trình trả giá đồng thời (Sequence Diagram)
- **Ảnh mẫu:** `fig_3_3_sequence.png`
- **Công cụ khuyên dùng:** StarUML (`Sequence Diagram`) hoặc Draw.io (dán code Mermaid bên dưới).

```mermaid
sequenceDiagram
    actor A as Đối tác A (Bidder)
    participant JS as Phòng Đấu Giá (JS Client)
    participant Hub as AuctionHub (SignalR)
    participant DB as SQL Server 2025 (Tx UPDLOCK)
    actor Others as Các đối tác khác

    A->>JS: 1. Bấm Đặt Giá (VD: 10.500.000 đ)
    JS->>Hub: 2. PlaceBid(maPhien, giaDau)
    Hub->>DB: 3. BeginTransaction + SELECT WITH (UPDLOCK, ROWLOCK)
    Note over DB: Khóa hàng tuần tự hóa: luồng B đến sau phải chờ Tx A xong
    DB-->>Hub: 4. Trả dữ liệu phiên & kiểm tra hết giờ / IsBlocked / sao / tự vượt giá

    alt Mức giá hợp lệ & Không xung đột điều kiện
        Hub->>DB: 5. Ghi LuotDauGia mới, cập nhật GiaHienTai, đánh dấu BI_VUOT_GIA
        opt Còn <= 30s & SoLanGiaHan < 10
            Hub->>DB: Cộng +45s vào ThoiDiemKetThuc (SoLanGiaHan++)
        end
        Hub->>DB: 6. SaveChangesAsync() + COMMIT TRANSACTION
        DB-->>Hub: Hoàn tất Commit
        Hub-->>JS: 7a. ReceiveNewBid (ẩn danh tên, giá mới)
        Hub-->>Others: 7b. Broadcast ReceiveNewBid tới Room Group (<300ms)
        JS-->>A: 8. DOM nhảy số tức thì
    else Hết giờ / Bị khóa / Thiếu sao / Tự vượt giá / Đã có người chốt cùng giá
        Hub->>DB: 9a. Rollback Transaction (Nếu hết giờ -> gọi Finalizer)
        Hub-->>JS: 9b. ReceiveBidError(thông báo lỗi)
        JS-->>A: 10. Hiển thị cảnh báo lỗi
    end
```

---

## 8. Hình 3.4 – Sơ đồ kiến trúc 3 tầng (3-Tier Architecture + Private Storage)
- **Ảnh mẫu:** `fig_3_4_architecture.png`
- **Công cụ khuyên dùng:** Draw.io hoặc StarUML (`Deployment Diagram`), có thể dán code Mermaid bên dưới vào Draw.io.

```mermaid
flowchart LR
    subgraph CLIENT ["TẦNG TRÌNH DIỄN (CLIENT TIER)"]
        BR["Trình duyệt Chrome / Edge\nHTML5 + Razor + Bootstrap 5"]
        SJS["SignalR JS Client\nPlaceBid / ReceiveNewBid"]
        RTC["WebRTC Live & AI Chat UI"]
    end

    subgraph SERVER ["TẦNG XỬ LÝ NGHIỆP VỤ (ASP.NET CORE 8 SERVER)"]
        CTRL["Controllers (MVC + Cookie Auth + RBAC)\nAuctionController, AccountController, ChatController\n/Auction/LegalDocument (Kiểm quyền tải file)"]
        HUB["SignalR AuctionHub & AuctionLifecycleService\nKhóa SQL UPDLOCK/ROWLOCK + Anti-Sniping +45s\nBackgroundService chốt phiên mỗi 5 giây"]
        SVC["EF Core 8 + AlmisAiAssistantService\n+ LegalKycValidator + EmailSenderService"]
        MW["IpSecurityMiddleware"]
    end

    subgraph DATA ["TẦNG DỮ LIỆU & LƯU TRỮ (DATA TIER)"]
        SQL[("Microsoft SQL Server 2025\n8 bảng chuẩn 3NF + RowVersion")]
        PRIV["Kho kín Storage/PrivateDocs/\n(CHẶN TRUY CẬP TĨNH NGOÀI wwwroot)\ndocuments/ | delivery/ | kyc/"]
        PUB["Kho công khai wwwroot/uploads/\nauctions/ | videos/"]
    end

    BR <-->|"HTTP/S"| CTRL
    SJS <-->|"WSS (WebSockets)"| HUB
    RTC <--> CTRL
    CTRL --> SVC
    SVC -->|"EF Core Parameterized SQL"| SQL
    CTRL -->|"FileStream có kiểm quyền 403"| PRIV
    CTRL -.-> PUB
```
