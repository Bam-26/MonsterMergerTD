# Verifikasi Batch A + perbaikan REV-A01 sampai REV-A05

Jalankan dari root repo:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tests/BatchA/Run.ps1
```

Runner memakai compiler Roslyn/Newtonsoft dari instalasi Visual Studio yang sudah ada. Tidak menginstal package atau mengubah ExecutionPolicy sistem. Semua executable, JSON, backup, dan file transaksi uji berada pada direktori TEMP baru `MonsterMergerTD-BatchA-*`. Save game pengguna tidak dibaca atau dihapus.

## Hasil dan batas pengujian otomatis

- 56 skenario dalam Release, DEVELOPMENT_BUILD, dan UNITY_EDITOR: 168 eksekusi.
- Smoke test tanpa simbol BATCH_A_TESTS pada ketiga konfigurasi, untuk memeriksa jalur produksi yang tidak menyertakan fault injection.
- Tujuh sumber produksi dikompilasi: SaveSystem, SaveData, PersistenceManager, GemManager, GameDebugConfig, ShopManager, dan TroopDatabase.
- Parsing sintaks atas 53 script Assets pada tiga konfigurasi.
- Test doubles menggantikan Unity API dan JsonUtility (menggunakan Newtonsoft). ShopManager dan TroopDatabase sekarang memakai implementasi produksi, bukan spy penghitung. TroopInstance/TroopSlot/UI masih doubles sederhana.
- Destroyed-object null dan UI yang melempar exception disimulasikan untuk menguji guard reset. OnDestroy dipanggil eksplisit; scheduler coroutine, binding scene, dan lifecycle native Unity belum diuji.
- Fixture literal mengikuti schema versi 1 di HEAD; bukan hasil menjalankan serializer Unity pada review ini.
- Kegagalan disk penuh/copy serta interupsi commit memakai IOException terkontrol pada checkpoint. Tidak mematikan proses/perangkat atau memenuhi disk pengguna.

## Perubahan dari implementasi Batch A awal

### REV-A01

ShopManager membersihkan Instance pada OnDestroy. Reset memakai pemeriksaan `!= null` milik Unity untuk GemManager, TroopDatabase, dan ShopManager, sehingga objek native yang sudah dihancurkan tidak dipanggil melalui operator null-conditional.

### REV-A02

Pemeriksa schema flat versi 1 memvalidasi field root, tipe nilai/elemen array, duplikasi key (termasuk escaped key), grammar JSON, dan batas angka sebelum JsonUtility. Nama field di objek bersarang tidak dapat menggantikan field root. Field asing ditolak untuk schema versi 1; file dipertahankan dan recovery dicoba. completedLevels dan field audio tetap opsional untuk legacy; audio yang tidak ada mendapat default eksplisit.

### REV-A03

Reset sekarang memiliki commit point yang jelas:

1. Tulis, flush, dan validasi `save.json.reset.tmp`; primary/backup lama belum disentuh.
2. Rename menjadi `save.json.reset`: jurnal ini adalah reset yang sudah committed.
3. Terbitkan primary baru, hapus semua backup progres lama, lalu hapus jurnal terakhir.

Kegagalan sebelum commit mengembalikan false dan mempertahankan primary/backup lama. Kegagalan cleanup setelah commit mengembalikan true agar data RAM mengikuti reset yang sudah durable. Jurnal tetap otoritatif, penulisan diblokir sementara, dan cleanup dicoba ulang saat load/save berikutnya. Load tidak pernah mengambil progres pra-reset selama jurnal committed ada. Jika jurnal tidak dapat dibaca/validasi, sistem gagal tertutup; jangan menghapusnya sembarangan karena itu dapat membuka recovery progres lama.

### REV-A04

Kegagalan membaca filesystem terpisah dari isi JSON korup. Primary terkunci/tidak terbaca tidak memicu load backup lama. Penulisan diblokir sampai LoadGame berhasil atau reset disengaja. Kegagalan I/O pada backup juga tidak memicu fallback ke backup yang lebih tua.

### REV-A05

File.Replace tidak melakukan fallback pada IOException biasa. Fallback hanya untuk NotSupportedException/PlatformNotSupportedException. Backup disalin, di-flush, dan divalidasi ke `save.json.bak.tmp`; backup lama tidak ditimpa saat copy. Rotasi rename memakai `save.json.bak.previous` sebagai recovery bila terputus. Primary dihapus hanya setelah backup penggantinya terpasang. Reset/delete menangani berkas tambahan ini.

## Regression yang ditambahkan

- Shop ditutup lalu reset; singleton cleared dan stale destroyed manager dilewati; shop baru membaca troop level 1.
- Field root hilang/bersarang, tipe salah, null array, key ganda/escaped, integer pecahan/overflow, angka tidak valid, trailing comma, escape/Unicode, dan default legacy.
- Reset gagal sebelum commit ketika primary korup dan backup adalah satu-satunya progres valid.
- Restart simulasi setelah reset committed dan setelah primary dipublikasikan; backup lama tidak hidup kembali.
- Primary atau backup terkunci; primary terbaru tidak diganti state backup lama.
- Fallback gagal saat copy parsial, sebelum flush, saat rotasi, setelah backup terpasang, dan setelah primary dihapus.
- Jalur produksi tanpa fault injection tetap menjalankan save, backup recovery, dan reset.

## Debug Batch A yang dipertahankan

Debug hanya aktif di Editor/Development Build dengan GameDebugConfig.enableDebugging. Release selalu menolak. Semua shortcut debug memakai Ctrl+Shift:

| Tombol | Fungsi |
|---|---|
| F1 / F2 / F3 | Sunny / Fog / Acid Rain |
| C | Tambah 5 coin |
| B / N | Paksa boss / periksa trigger boss |
| F8 / F9 | Reset backstory / reset progres |

Angka 1–3 tetap memilih slot. Menahan shortcut tidak mengulang reset dan beberapa komponen menu tidak memproses key yang sama dua kali dalam satu frame.

## Verifikasi manual Unity yang masih diperlukan

Gunakan profil OS pengujian dengan penyimpanan terpisah dari progres utama.

1. Unity 2022.3.62f2: periksa import/Console dan jalankan Main Menu → Shop → Main Menu → reset. Tidak boleh ada MissingReferenceException. Buka Shop lagi; saldo nol dan troop kembali level 1.
2. Reset setelah gem/upgrade terkumpul; pastikan kedua UI gem berubah, saldo lama tidak bisa dibelanjakan, audio bertahan, dan restart tetap melihat progres reset.
3. Jalankan tutorial lengkap/skip dan transisi normal sebagai smoke test. Aturan tutorial/combat/balancing tidak diubah.
4. Uji debug nonaktif, aktif, dan Release dengan prefab debug aktif. Periksa modifier, hold/release, slot 1–3, dan shortcut normal.
5. Pada data profil uji, verifikasi JsonUtility asli dengan schema versi 1, missing completedLevels, string Unicode, serta JSON salah struktur; primary salah struktur harus ditolak dan backup valid dipakai.
6. Verifikasi backup recovery pada target filesystem/platform. Fault injection harness tidak membuktikan ketahanan terhadap kehilangan daya fisik atau seluruh perilaku filesystem.

Jangan merusak/reset save pemain nyata untuk menjalankan checklist ini. Jurnal korup memerlukan recovery manual yang disengaja; sistem mempertahankan file dan memblokir save daripada menghidupkan progres lama atau menimpanya dengan default.
