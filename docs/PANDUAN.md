# BELLin: Panduan Instalasi dan Penggunaan

BELLin adalah aplikasi bel otomatis untuk kantor dan pabrik. Aplikasi berjalan di background (System Tray) seperti media player, punya scheduling engine sendiri, dan **tidak memakai Windows Task Scheduler**.

## 1. Instalasi

### Opsi A: Installer (disarankan)
1. Jalankan `BELLin-Setup-<versi>.exe`.
2. Biarkan opsi **"Jalankan BELLin otomatis setelah login Windows"** tercentang.
3. Klik Install, lalu Finish. BELLin langsung berjalan dan ikonnya muncul di System Tray (pojok kanan bawah, dekat jam).

Persyaratan: Windows 10 atau 11 (64-bit). .NET sudah disertakan, tidak perlu memasang apa pun.
Installer memasang untuk pengguna saat ini tanpa hak Administrator. Pilih "semua pengguna" di dialog awal jika diperlukan.

### Opsi B: Portable
1. Ekstrak `BELLin-Portable.zip` ke folder mana saja (misalnya `D:\BELLin`). Jangan ke `C:\Program Files` karena data disimpan di folder `Data` di sebelah program.
2. Jalankan `BELLin.exe`.
3. Semua jadwal, log, dan audio kustom tersimpan di folder `Data\` di samping aplikasi, sehingga seluruh folder bisa dipindah atau disalin ke PC lain.

## 2. Mulai Cepat

Saat pertama dijalankan, BELLin berisi **jadwal contoh Senin–Jumat** (07:55, 08:00, 10:00, 10:15, 12:00, 13:00, 15:00, 15:15, 17:00) dan 6 audio bawaan. Ubah atau hapus sesuai kebutuhan di halaman **Jadwal Bel**.

1. **Jadwal Bel** → *Tambah Jadwal*: isi keterangan, jam, hari, dan pilih suara.
2. Klik **▶ Coba Suara** untuk memastikan speaker menyala dan volume pas. Semua suara pada jadwal diputar berurutan.
3. Tutup jendela dengan tombol **X**. Aplikasi tetap berjalan di System Tray dan bel tetap berbunyi.

Status di dashboard harus **RUNNING**. Jika **PAUSED** atau **STOPPED**, bel tidak berbunyi.

## 3. Menu Aplikasi

| Menu | Fungsi |
|---|---|
| **Dashboard** | Jam real-time, bel berikutnya + countdown, tombol Play/Pause/Resume/Stop, volume utama, jadwal hari ini beserta statusnya. |
| **Jadwal Bel** | Tambah, ubah (klik dua kali), duplikat, hapus, aktif/nonaktif. Jenis: setiap hari, mingguan (pilih hari), tanggal tertentu. Bisa dijadikan *jadwal khusus* yang menggantikan jadwal reguler. |
| **Audio / Suara** | Tambah file MP3, WAV, WMA, AAC, M4A, FLAC. Ganti nama, hapus, putar. |
| **Grup / Shift** | Kelompokkan jadwal (Shift 1, 2, 3). Matikan satu grup untuk menghentikan semua bel di dalamnya. |
| **Hari Libur** | Tanggal atau rentang tanggal tanpa bel (libur nasional, perusahaan, hari khusus). |
| **Activity Log** | Riwayat bel yang berbunyi, dilewati, atau gagal, beserta alasannya. Filter tanggal, status, kata kunci, ekspor CSV. |
| **Pengaturan** | Tema gelap/terang, auto-start, kebijakan bel terlewat, perangkat audio, backup/restore. |
| **Panduan** | Tur aplikasi, langkah memulai, dan latihan langsung dengan data contoh. Data asli tidak berubah dan bel tetap berbunyi selama latihan. |

### Memilih dan menghapus banyak item
Daftar di **Jadwal Bel, Audio / Suara, Grup / Shift, Hari Libur, dan Activity Log** mendukung pilihan ganda:
- Tahan **Ctrl** untuk menambah pilihan satu per satu, atau **Shift** untuk memilih rentang.
- Klik **Pilih Semua** untuk memilih seluruh baris yang sedang tampil (sesuai filter).
- Klik **Hapus Terpilih** atau tekan tombol **Delete**. Aplikasi menampilkan konfirmasi berisi daftar yang akan dihapus.
- Suara bawaan tidak ikut terhapus. Menghapus grup hanya melepas jadwalnya dari grup, jadwal tetap ada.

### Tombol kontrol
- **PLAY**: mengaktifkan sistem (saat STOPPED).
- **PAUSE**: menjeda seluruh bel otomatis dan menghentikan bel yang sedang berbunyi.
- **RESUME**: melanjutkan dari PAUSED. Bel yang jatuh tempo saat dijeda dicatat sebagai *dilewati*, tidak dibunyikan terlambat.
- **STOP**: menghentikan bel dan menonaktifkan sistem.

### Menu System Tray
Klik kiri ikon untuk membuka dashboard. Klik kanan untuk: Open Dashboard, Play, Pause, Resume, Stop, Exit Application.
**Exit Application** benar-benar menutup BELLin, dan bel tidak akan berbunyi sampai aplikasi dibuka lagi.

### Opsi per jadwal
- **Beberapa suara berurutan** dalam satu jadwal (atur urutan dengan ▲ ▼).
- **Volume** 0–100% per jadwal (dikalikan dengan volume utama di dashboard).
- **Durasi maks**: 0 = putar sampai selesai. Jika durasi lebih panjang dari file, suara diulang sampai durasi tercapai (cocok untuk sirine).
- **Ulangi** sekian kali dan **jeda** antar putar.
- **Jadwal khusus**: hari atau tanggal tertentu. Dengan opsi *Gantikan jadwal reguler*, jadwal reguler pada grup yang sama (atau semua, jika tanpa grup) tidak berbunyi pada hari itu.

Hari libur mengalahkan semua jadwal, termasuk jadwal khusus. Jika pabrik tetap bekerja pada tanggal merah, nonaktifkan entri liburnya.

### Bahasa dan nada default
- **Pengaturan → Tampilan → Bahasa / Language**: pilih Bahasa Indonesia atau English. Berlaku langsung tanpa restart dan tersimpan. Nama jadwal, grup, dan suara buatan Anda tidak diterjemahkan. Riwayat log lama ikut tampil dalam bahasa yang dipilih.
- Nada default bel adalah **Bel Sekolah (Default)** (`school_bell.mp3`): dipakai jadwal contoh dan otomatis terpilih saat membuat jadwal baru.

### Popup Support Developer, Tentang, dan Update
- Saat BELLin dibuka manual, muncul popup **"Aplikasi ini gratis"** berisi QR Saweria (saweria.co/reksayp) dan kode PC, misalnya `BELL-7KQ4-M2XP`. Popup tidak muncul saat BELLin start otomatis ke tray.
- Tulis kode itu di kolom pesan Saweria. Setelah donasi masuk, popup hilang sendiri dan tidak muncul lagi di PC itu, termasuk setelah pasang ulang. BELLin hanya mengirim kode PC ke server ASKER untuk mengeceknya.
- Bagian bawah jendela menampilkan watermark **Powered by ASKER**.
- **Pengaturan → Tentang**: versi, copyright ASKER, QR/link Saweria, kontak admin@hdt-bersama.web.id.
- **Update**: BELLin memeriksa rilis terbaru di GitHub 10 detik setelah dijalankan dan tiap 6 jam (diulang tiap 10 menit jika internet belum tersambung). Jika ada versi baru, muncul popup dengan tombol **Unduh & Pasang**, juga saat jendela tersembunyi di System Tray. Setelah terpasang, BELLin terbuka lagi sendiri. **Nanti** mengingatkan lagi besok, **Lewati versi ini** tidak menampilkan versi itu lagi. Bisa juga manual lewat **Periksa Update**, dan dimatikan lewat "Periksa update otomatis". Mode portable diarahkan ke halaman unduhan.

## 4. Konfigurasi Windows Startup

BELLin memakai **Registry Run milik pengguna** (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, nama nilai `BELLin`). Tidak memakai Task Scheduler dan tidak perlu Administrator.

- **Mengaktifkan/menonaktifkan**: *Pengaturan → Windows Startup → "Jalankan BELLin otomatis setelah login Windows"*.
- Saat auto-start, BELLin berjalan dengan opsi `--minimized` (langsung ke System Tray) jika **"Mulai tersembunyi di System Tray"** dicentang.
- Auto-start terjadi **setelah pengguna login**. Untuk PC bel yang menyala otomatis, aktifkan **auto-login Windows** untuk akun tersebut dan atur BIOS *Power on after AC loss* bila perlu.
- Setelah aplikasi dipindah atau di-update, path auto-start diperbarui otomatis saat BELLin dibuka.
- Cek manual: Task Manager → tab **Startup apps** (Aplikasi startup) → BELLin.

Status sistem (RUNNING/PAUSED/STOPPED) dan seluruh jadwal dipulihkan saat aplikasi dibuka kembali.

## 5. Keandalan

- Scheduling engine berjalan di thread terpisah dari tampilan, jadi tetap aktif saat jendela ditutup atau di-minimize.
- Setiap detik engine memeriksa seluruh rentang waktu sejak pemeriksaan terakhir, jadi tidak ada jadwal yang terlewat karena timer terlambat, sleep, perubahan jam Windows, atau pergantian hari.
- Setiap kemunculan jadwal punya kunci unik (jadwal + tanggal + jam), sehingga **tidak pernah berbunyi dua kali**, termasuk saat jam Windows dimundurkan.
- Audio hilang atau perangkat audio bermasalah dicatat di Activity Log, dan jadwal lain tetap jalan.
- Jika komputer mati atau aplikasi ditutup, jadwal tentu tidak berbunyi. Saat aplikasi aktif lagi, bel yang terlewat diproses sesuai **Pengaturan → Bel yang terlewat**: dibunyikan bila keterlambatannya masih dalam toleransi (default 2 menit), selain itu dilewati dan dicatat.
- Pemeriksaan watchdog memulai ulang engine bila loop berhenti tak terduga. Pemutaran audio selalu dibebaskan setelah selesai.
- Penggunaan CPU dan RAM rendah. Tampilan jam hanya diperbarui saat jendela terlihat.

## 6. Backup dan Restore

*Pengaturan → Backup & Restore*:
- **Backup Konfigurasi** membuat satu file ZIP berisi database, jadwal, grup, hari libur, pengaturan, dan audio kustom.
- **Restore** mengganti seluruh konfigurasi dengan isi backup. Kondisi sebelum restore otomatis disimpan di folder `Backups`.

Lokasi data: `%LocalAppData%\BELLin` (terpasang) atau `Data\` di samping aplikasi (portable). Tombol *Buka Folder Data* ada di Pengaturan. File database: `bell.db` (SQLite).

## 7. Pemecahan Masalah

| Masalah | Solusi |
|---|---|
| Bel tidak berbunyi | Cek status dashboard (harus RUNNING), volume utama dan volume Windows, perangkat audio di Pengaturan, dan Activity Log untuk alasannya. |
| Ikon tray tidak terlihat | Klik panah ^ di taskbar. Bisa di-pin lewat *Settings → Personalization → Taskbar → Other system tray icons*. |
| Tidak jalan otomatis saat Windows menyala | Pastikan opsi auto-start aktif, dan Windows login otomatis (lihat bagian 4). |
| Audio tidak terbaca | Gunakan MP3 atau WAV standar. Format langka bisa dikonversi dulu. |
| Aplikasi tertutup sendiri | Lihat `Logs\crash.log` di folder data. |

## 8. Untuk Developer

Struktur project:
```
BELLin/
├─ src/OfficeBellSystem/          Kode sumber (WPF, .NET 8)
│  ├─ Data/Database.cs            Akses SQLite, skema, seed
│  ├─ Services/SchedulerEngine.cs Scheduling engine
│  ├─ Services/BellPlayer.cs      Pemutar audio (NAudio)
│  ├─ Services/TrayService.cs     System Tray
│  ├─ Services/StartupService.cs  Auto-start (Registry Run)
│  ├─ Services/BackupService.cs   Backup/restore ZIP
│  ├─ Views/                      Halaman UI
│  ├─ Themes/                     Tema gelap/terang + gaya kontrol
│  └─ Sounds/                     6 audio bawaan (WAV)
├─ installer/BELLin.iss           Skrip Inno Setup
├─ build.bat                      Build penuh (publish + portable + installer)
└─ .github/workflows/build.yml    Build otomatis di GitHub Actions
```

Membangun di Windows: pasang **.NET 8 SDK** dan **Inno Setup 6**, lalu jalankan `build.bat`. Hasil di `dist\`.
Tanpa Windows lokal: unggah folder ini ke repository GitHub, buka tab **Actions → Build BELLin → Run workflow**, lalu unduh hasilnya dari *Artifacts*.
