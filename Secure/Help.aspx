<%@ Page Title="INSPEC Help Center" Language="C#" MasterPageFile="~/MasterPages/Site1.Master" AutoEventWireup="true" %>
<asp:Content ID="HelpHead" ContentPlaceHolderID="head" runat="server">
    <link rel="stylesheet" type="text/css" href="../CSSCus/help.css" />
</asp:Content>
<asp:Content ID="HelpBody" ContentPlaceHolderID="ContentPlaceHolder1" runat="server">
<main class="help-page">
    <section class="help-hero">
        <div class="help-hero-copy">
            <div class="help-eyebrow"><i class="bi bi-life-preserver me-2"></i>USER GUIDE</div>
            <h1>INSPEC Help Center</h1>
            <p>Panduan penggunaan INSPEC untuk inspeksi lapangan, approval, pemantauan jadwal, dan modul operasional lainnya.</p>
            <div class="help-search-wrap">
                <i class="bi bi-search" aria-hidden="true"></i>
                <input id="helpSearch" type="search" class="form-control" placeholder="Cari panduan, menu, atau masalah..." autocomplete="off" aria-label="Cari artikel Help" />
                <button type="button" id="btnHelpClear" class="btn btn-sm btn-light" aria-label="Hapus pencarian">Clear</button>
            </div>
            <div id="helpSearchSummary" class="help-search-summary" aria-live="polite">Menampilkan semua panduan.</div>
        </div>
        <div class="help-hero-actions">
            <button type="button" id="btnHelpPrint" class="btn btn-light"><i class="bi bi-printer me-2"></i>Print / Save PDF</button>
        </div>
    </section>

    <div id="helpCategoryFilters" class="help-category-bar" role="group" aria-label="Filter kategori panduan">
        <button type="button" class="help-category active" data-help-category="all">Semua</button>
        <button type="button" class="help-category" data-help-category="basics">Dasar</button>
        <button type="button" class="help-category" data-help-category="staff">Staff</button>
        <button type="button" class="help-category" data-help-category="spv">SPV</button>
        <button type="button" class="help-category" data-help-category="chief">Chief</button>
        <button type="button" class="help-category" data-help-category="schedule">Jadwal</button>
        <button type="button" class="help-category" data-help-category="offline">Offline & Sync</button>
        <button type="button" class="help-category" data-help-category="admin">Administrator</button>
        <button type="button" class="help-category" data-help-category="modules">Modul Lain</button>
    </div>

    <div class="help-layout">
        <aside class="help-toc">
            <div class="help-toc-title">DAFTAR PANDUAN</div>
            <a href="#help-basics"><span>01</span> Mulai menggunakan INSPEC</a>
            <a href="#help-staff"><span>02</span> Staff – Inspection Entry</a>
            <a href="#help-checklist"><span>03</span> Checklist, foto & summary</a>
            <a href="#help-offline"><span>04</span> Draft, offline & Sync</a>
            <a href="#help-spv"><span>05</span> SPV – Inspection Approval</a>
            <a href="#help-chief"><span>06</span> Chief – Batch Approval</a>
            <a href="#help-schedule"><span>07</span> Outstanding Inspection</a>
            <a href="#help-admin"><span>08</span> Master & Template</a>
            <a href="#help-workorder"><span>09</span> Work Orders</a>
            <a href="#help-dailylog"><span>10</span> Daily Log</a>
            <a href="#help-meter"><span>11</span> Meter Reading</a>
            <a href="#help-special"><span>12</span> Modul inspeksi khusus</a>
            <a href="#help-profile"><span>13</span> Profile & Settings</a>
            <a href="#help-faq"><span>14</span> FAQ & Troubleshooting</a>
            <div class="help-toc-note"><i class="bi bi-info-circle me-1"></i>Menu yang terlihat bergantung pada hak akses akun, Section, dan modul yang diaktifkan.</div>
        </aside>

        <div class="help-articles" id="helpArticles">
            <article class="help-article" id="help-basics" data-help-category="basics">
                <div class="help-article-kicker">01 · DASAR</div>
                <h2>Mulai menggunakan INSPEC</h2>
                <p class="help-lead">INSPEC adalah workspace operasional untuk menjalankan inspeksi, mengelola approval, memantau pekerjaan, dan mengirim data dari perangkat ke server.</p>
                <div class="help-callout help-callout-info"><i class="bi bi-info-circle-fill"></i><div><strong>Akses berbasis hak pengguna.</strong><br />Tidak semua user melihat menu yang sama. Menu dan data mengikuti authorization, Company, Location, Section, serta tanggung jawab pengguna.</div></div>
                <h3>Kenali bagian utama layar</h3>
                <ul>
                    <li><strong>Sidebar:</strong> membuka Dashboard dan modul yang diizinkan untuk akun.</li>
                    <li><strong>Company selector:</strong> memilih Company / Location aktif. Pastikan workspace yang dipilih benar sebelum membuat atau memeriksa transaksi.</li>
                    <li><strong>Connection status:</strong> menunjukkan kondisi koneksi aplikasi.</li>
                    <li><strong>Sync:</strong> mengirim transaksi lokal yang menunggu sinkronisasi. Badge menunjukkan jumlah data yang masih menunggu.</li>
                    <li><strong>Profile:</strong> membuka pengaturan profil, informasi akun, dan tema tampilan.</li>
                </ul>
                <h3>Dashboard</h3>
                <p>Dashboard menampilkan ringkasan dan shortcut modul yang tersedia, termasuk Inspections, Work Orders, serta Meter Readings untuk jenis layanan yang aktif. Angka ringkasan membantu melihat pekerjaan yang menunggu input atau sinkronisasi; buka modul terkait untuk melihat daftar dan detailnya.</p>
                <h3>Peran yang umum digunakan</h3>
                <div class="help-role-grid">
                    <div><span class="help-role-label">STAFF / TECHNICIAN</span><p>Membuat inspeksi, mengisi checklist dan bukti, menyimpan draft, lalu mengirim data melalui Sync.</p></div>
                    <div><span class="help-role-label">SPV</span><p>Memeriksa hasil inspeksi dari Section yang menjadi tanggung jawab dan melakukan approval atau void.</p></div>
                    <div><span class="help-role-label">CHIEF</span><p>Meninjau approval batch dari SPV dan memantau jadwal inspeksi yang belum selesai.</p></div>
                    <div><span class="help-role-label">ADMINISTRATOR</span><p>Mengelola master, template, peta titik inspeksi, serta konfigurasi email sesuai hak akses.</p></div>
                </div>
            </article>

            <article class="help-article" id="help-staff" data-help-category="staff">
                <div class="help-article-kicker">02 · STAFF / TECHNICIAN</div>
                <h2>Melakukan Inspection Entry</h2>
                <p class="help-lead">Gunakan menu <strong>Inspection</strong> untuk membuat transaksi baru sesuai Section dan jenis inspeksi yang menjadi tanggung jawab akun.</p>
                <ol class="help-steps">
                    <li><strong>Buka Inspection.</strong> Pada layar daftar inspeksi, pilih tindakan untuk membuat inspeksi baru.</li>
                    <li><strong>Pilih Inspection Type.</strong> Daftar jenis inspeksi mengikuti Section / akses akun.</li>
                    <li><strong>Pilih Inspection Template.</strong> Template harus sesuai dengan Type dan Detail yang dipilih. Template menentukan pertanyaan, jenis jawaban, dan persyaratan inspeksi.</li>
                    <li><strong>Pilih Inspection Detail.</strong> Pilih lokasi atau objek yang akan diperiksa. Untuk detail Tenant, pilih Tenant dan Suite No. jika field tersebut tersedia.</li>
                    <li><strong>Pilih Schedule Time.</strong> Pilih jam yang sesuai apabila detail memiliki jadwal. Untuk detail tanpa jadwal, pilihan waktu tidak diperlukan.</li>
                    <li><strong>Periksa parameter awal.</strong> Bila transaksi memakai mode Exception, pilih alasan Exception yang sesuai sebelum memulai.</li>
                    <li><strong>Mulai inspeksi.</strong> Tombol Start akan aktif setelah pilihan wajib dan kombinasi Type, Template, Detail, serta jadwal valid.</li>
                </ol>
                <div class="help-callout help-callout-warning"><i class="bi bi-exclamation-triangle-fill"></i><div><strong>Jangan memilih jadwal secara sembarang.</strong><br />Schedule Time harus sesuai slot pekerjaan yang benar. Slot yang salah dapat membuat pemantauan Outstanding Inspection tetap menunjukkan jadwal yang belum selesai.</div></div>
                <h3>Mode inspeksi</h3>
                <ul>
                    <li><strong>STANDARD:</strong> inspeksi dikerjakan sebagai satu transaksi checklist.</li>
                    <li><strong>BATCH / point-based:</strong> inspeksi dapat memiliki banyak point. Selesaikan point yang relevan dan periksa daftar point agar tidak ada yang terlewat.</li>
                    <li><strong>MAP / DYNAMIC:</strong> bila tersedia, gunakan tab MAP atau Point Navigator untuk menemukan dan membuka titik inspeksi. Daftar point dapat dicari dan difilter berdasarkan status.</li>
                </ul>
                <h3>Memeriksa dan melanjutkan transaksi</h3>
                <p>Gunakan tombol <strong>Back to List</strong> untuk kembali ke daftar. Draft dapat dibuka kembali oleh pemiliknya pada perangkat yang menyimpannya. Transaksi yang sudah Complete dan tersinkron ke server umumnya bersifat read-only untuk input Staff.</p>
            </article>

            <article class="help-article" id="help-checklist" data-help-category="staff">
                <div class="help-article-kicker">03 · STAFF / TECHNICIAN</div>
                <h2>Checklist, foto, remark & Final Summary</h2>
                <h3>Checklist</h3>
                <ul>
                    <li>Isi setiap bagian checklist mengikuti instruksi pada Template.</li>
                    <li>Untuk item dengan pilihan jawaban, pilih kondisi yang benar. Untuk item angka, masukkan nilai dan satuan sesuai instruksi.</li>
                    <li>Pada inspeksi point-based, pilih kondisi point seperti <strong>NORMAL</strong> atau <strong>ABNORMAL</strong> jika kontrol tersebut tersedia. Isi Abnormal Remark apabila diminta.</li>
                    <li>Item yang wajib diisi ditentukan oleh konfigurasi Template Version. Item wajib yang belum lengkap akan menghalangi proses Complete.</li>
                </ul>
                <h3>Foto BEFORE / AFTER</h3>
                <p>Persyaratan foto berasal dari Template Version yang digunakan saat inspeksi dibuat.</p>
                <div class="help-requirement-grid">
                    <div><strong>NONE</strong><span>Tidak ada foto yang diwajibkan oleh template.</span></div>
                    <div><strong>BEFORE</strong><span>Minimal satu foto BEFORE diperlukan sebelum checklist dapat dibuka dan diselesaikan.</span></div>
                    <div><strong>AFTER</strong><span>Foto AFTER diperlukan sebelum inspeksi dapat di-Complete.</span></div>
                    <div><strong>BOTH</strong><span>Minimal satu foto BEFORE dan satu foto AFTER diperlukan.</span></div>
                </div>
                <p>Gunakan kamera perangkat atau pemilih foto yang tersedia. Periksa preview agar foto sesuai dengan objek dan kondisi inspeksi.</p>
                <h3>Final Inspection Summary</h3>
                <p>Tulis ringkasan hasil pemeriksaan, tindakan yang dilakukan, dan kondisi akhir objek. Kolom ini wajib diisi bila Template Version mewajibkan Summary. Pada <strong>Exception Inspection</strong>, Final Inspection Summary tetap wajib walaupun template normal tidak mewajibkannya.</p>
                <h3>Exception Inspection</h3>
                <p>Gunakan mode Exception hanya untuk kondisi yang memang memenuhi alasan pengecualian. Pilih salah satu alasan yang tersedia:</p>
                <ul>
                    <li><strong>UNDER_REPAIR</strong> – objek sedang dalam perbaikan.</li>
                    <li><strong>OUT_OF_SERVICE</strong> – objek tidak beroperasi / tidak dapat digunakan.</li>
                    <li><strong>ACCESS_RESTRICTED</strong> – akses ke objek dibatasi.</li>
                    <li><strong>OTHER</strong> – alasan lain yang perlu dijelaskan.</li>
                </ul>
                <p>Dalam mode Exception, persyaratan checklist dan foto normal dapat dikecualikan sesuai alur Exception. Namun, Exception Reason dan Final Inspection Summary tetap harus diisi sebelum Complete. Jelaskan kondisi sebenarnya secara jelas pada Summary.</p>
                <h3>Follow Up</h3>
                <p>Apabila template meminta rekomendasi tindak lanjut dan pilihan <strong>Recommend Follow Up</strong> digunakan, pilih Responsible Section dan isi Follow Up Work Order Description. Pastikan uraian menjelaskan pekerjaan lanjutan yang diperlukan.</p>
                <div class="help-callout help-callout-warning"><i class="bi bi-exclamation-circle-fill"></i><div><strong>Sebelum menekan Submit:</strong><br />Periksa checklist, foto sesuai requirement, Exception Reason bila Exception, Final Summary bila wajib, dan Follow Up bila direkomendasikan.</div></div>
            </article>

            <article class="help-article" id="help-offline" data-help-category="offline">
                <div class="help-article-kicker">04 · OFFLINE & SYNC</div>
                <h2>Draft, koneksi dan sinkronisasi</h2>
                <p>Halaman Inspection dirancang agar transaksi tertentu dapat dikerjakan saat koneksi tidak tersedia. Data yang belum dikirim disimpan pada penyimpanan lokal browser/perangkat.</p>
                <h3>Perbedaan Save Draft dan Submit</h3>
                <ul>
                    <li><strong>Save Draft:</strong> menyimpan pekerjaan yang belum selesai pada perangkat. Draft dapat dilanjutkan kembali oleh akun pemiliknya.</li>
                    <li><strong>Submit / Complete:</strong> menandai inspeksi selesai dan menyiapkan transaksi untuk dikirim ke server. Jika perangkat offline, transaksi tetap menunggu Sync.</li>
                    <li><strong>Synced:</strong> transaksi telah berhasil disinkronkan dan tersimpan di server.</li>
                </ul>
                <h3>Menjalankan Sync</h3>
                <ol class="help-steps">
                    <li>Pastikan perangkat mempunyai koneksi internet yang stabil.</li>
                    <li>Login menggunakan akun pemilik transaksi.</li>
                    <li>Tekan tombol <strong>Sync</strong> pada top bar.</li>
                    <li>Tunggu proses selesai dan periksa badge Pending Sync serta daftar transaksi.</li>
                    <li>Jika ada pesan gagal, baca pesan tersebut dan ikuti tindakan yang disarankan. Perbaiki koneksi atau data yang diminta, lalu ulangi Sync.</li>
                </ol>
                <div class="help-callout help-callout-danger"><i class="bi bi-shield-exclamation"></i><div><strong>Jangan hapus data browser / site data sebelum semua transaksi Pending Sync berhasil terkirim.</strong><br />Draft lokal dan foto yang belum tersinkron dapat hilang bila penyimpanan browser dibersihkan atau perangkat diganti.</div></div>
                <h3>Data milik akun</h3>
                <p>Transaksi lokal diikat ke akun pemiliknya. Jangan berpindah akun untuk mengirim transaksi milik teknisi lain. Bila ada konflik sinkronisasi, periksa informasi konflik dan ikuti pilihan penyelesaian yang ditampilkan aplikasi.</p>
            </article>

            <article class="help-article" id="help-spv" data-help-category="spv">
                <div class="help-article-kicker">05 · SUPERVISOR</div>
                <h2>SPV – Inspection Approval</h2>
                <p>Workspace SPV menampilkan inspeksi yang telah diselesaikan Staff pada Section yang berada dalam kewenangan supervisor.</p>
                <h3>Filter dan tab</h3>
                <ul>
                    <li><strong>Section:</strong> membatasi daftar ke Section yang diizinkan.</li>
                    <li><strong>Batch Status:</strong> melihat transaksi yang belum dikirim ke Chief atau yang sudah berada dalam batch Chief.</li>
                    <li><strong>Inspection Type / Detail / Schedule Time / Template:</strong> mempersempit daftar inspeksi.</li>
                    <li><strong>Inspection Date:</strong> rentang tanggal pelaksanaan inspeksi.</li>
                    <li><strong>Approved Date, Batch Sent Date, Void Date:</strong> filter tanggal sesuai tab/status yang sedang dilihat.</li>
                    <li><strong>Outstanding:</strong> inspeksi yang masih menunggu keputusan SPV.</li>
                    <li><strong>Approved:</strong> inspeksi yang sudah disetujui.</li>
                    <li><strong>Batch Submitted:</strong> inspeksi yang sudah dimasukkan ke batch Chief. Status ini menunjukkan bahwa inspeksi sudah dibatch, bukan berarti Chief sudah menyetujuinya.</li>
                    <li><strong>Void:</strong> transaksi yang sudah berstatus Void.</li>
                </ul>
                <h3>Memeriksa dan memutuskan</h3>
                <ol class="help-steps">
                    <li>Atur filter untuk menemukan inspeksi yang akan diperiksa.</li>
                    <li>Buka nomor inspeksi untuk melihat detail.</li>
                    <li>Periksa tab <strong>PARAMETERS</strong> dan <strong>CHECKLIST</strong>, termasuk hasil, remark, foto, dan Final Summary.</li>
                    <li>Isi <strong>Supervisor Remark</strong> bila diperlukan.</li>
                    <li>Pilih <strong>Approve</strong> untuk menyetujui atau <strong>Void</strong> bila transaksi memang harus dibatalkan. Pastikan keputusan sudah benar sebelum dikonfirmasi.</li>
                </ol>
                <h3>Batch ke Chief</h3>
                <p>Untuk transaksi yang memenuhi kriteria, pilih beberapa inspeksi lalu gunakan <strong>Preview</strong> untuk meninjau laporan atau <strong>Send to CHIEF</strong> untuk mengirimkannya ke proses batch Chief. Pengiriman batch hanya tersedia untuk kombinasi workflow yang memenuhi aturan aplikasi.</p>
                <p>Gunakan <strong>Select All</strong> dengan hati-hati karena pilihan mengikuti hasil filter aktif. Pagination membantu berpindah halaman; periksa jumlah pilihan sebelum melakukan tindakan batch.</p>
            </article>

            <article class="help-article" id="help-chief" data-help-category="chief">
                <div class="help-article-kicker">06 · CHIEF</div>
                <h2>Chief – Batch Approval</h2>
                <p>Workspace Chief digunakan untuk memeriksa batch dari SPV, melihat batch yang sudah disetujui, dan memantau inspeksi terjadwal yang belum selesai.</p>
                <h3>Outstanding Batch</h3>
                <ul>
                    <li>Menampilkan batch yang menunggu keputusan Chief.</li>
                    <li>Filter utama meliputi Section serta rentang SPV Approved From / Thru. Akun administrator tertentu dapat memilih Profit Center.</li>
                    <li>Buka batch untuk memeriksa daftar inspeksi dan ringkasan laporan.</li>
                    <li>Gunakan <strong>Preview Reports</strong> untuk meninjau laporan. Bila file laporan perlu dipulihkan, gunakan tindakan <strong>Repair Reports</strong> yang tersedia.</li>
                    <li>Gunakan <strong>Approve Batch</strong> untuk menyetujui batch setelah pemeriksaan selesai.</li>
                    <li>Tindakan Void dapat digunakan untuk transaksi yang memang harus dibatalkan; periksa pilihan dan konfirmasi sebelum menjalankannya.</li>
                </ul>
                <h3>Batch Approved</h3>
                <p>Menampilkan batch yang sudah disetujui Chief. Gunakan filter tanggal Chief Approved untuk menemukan batch berdasarkan tanggal persetujuan.</p>
                <h3>Pagination dan filter</h3>
                <p>Gunakan pilihan Rows per page untuk menentukan jumlah baris, tombol First / Previous / Next / Last untuk berpindah halaman, atau Go to page untuk menuju halaman tertentu. Filter yang diubah akan memengaruhi daftar yang ditampilkan.</p>
            </article>

            <article class="help-article" id="help-schedule" data-help-category="schedule">
                <div class="help-article-kicker">07 · MONITORING JADWAL</div>
                <h2>Outstanding Inspection</h2>
                <p>Tab <strong>Outstanding Inspection</strong> pada workspace Chief adalah monitor jadwal. Tab ini berbeda dari Outstanding Batch: fungsinya menunjukkan jadwal inspeksi yang belum memiliki transaksi Complete pada tanggal yang dipilih.</p>
                <h3>Filter yang tersedia</h3>
                <ul>
                    <li><strong>Inspection Date:</strong> tanggal yang akan diperiksa. Default-nya tanggal hari ini.</li>
                    <li><strong>Profit Center:</strong> tersedia untuk login administrator <strong>sa</strong>.</li>
                    <li><strong>Section:</strong> membatasi jadwal berdasarkan Section yang dapat diakses.</li>
                    <li><strong>Inspection Type:</strong> memilih jenis inspeksi.</li>
                    <li><strong>Detail Type:</strong> memilih detail di bawah Inspection Type yang dipilih.</li>
                </ul>
                <h3>Membaca hasil</h3>
                <ul>
                    <li><strong>Inspection Type:</strong> gabungan nama Inspection Type dan Detail Name.</li>
                    <li><strong>Schedule Time:</strong> daftar waktu yang masih belum ditemukan sebagai inspeksi Complete untuk tanggal dan kombinasi Section, Type, serta Detail tersebut.</li>
                    <li><strong>Sorting:</strong> klik judul kolom Inspection Type untuk mengurutkan A–Z; klik kembali untuk Z–A.</li>
                    <li><strong>Pagination:</strong> pilih 10, 20, 50, atau 100 baris per halaman, kemudian gunakan navigasi First / Previous / Next / Last atau Go to page.</li>
                </ul>
                <div class="help-callout help-callout-info"><i class="bi bi-lightbulb-fill"></i><div><strong>Bagaimana satu jadwal dianggap selesai?</strong><br />Monitor mencari transaksi aktif dengan status <strong>DONE</strong> yang cocok dengan Company, Location, Section, Inspection Type, Detail, tanggal inspeksi, dan Schedule Time. Approval SPV atau Chief bukan syarat agar jadwal tersebut dihitung selesai.</div></div>
                <p>Karena monitor membaca data di server, transaksi yang masih tersimpan lokal dan belum berhasil Sync dapat tetap terlihat sebagai jadwal outstanding. Pastikan juga waktu jadwal yang dipilih pada transaksi Staff sesuai dengan slot master.</p>
            </article>

            <article class="help-article" id="help-admin" data-help-category="admin">
                <div class="help-article-kicker">08 · ADMINISTRATOR</div>
                <h2>Master Data, Template & konfigurasi</h2>
                <p>Bagian ini ditujukan untuk pengguna yang diberi hak akses pengelolaan. Perubahan master dan template dapat memengaruhi pilihan Staff serta validasi transaksi.</p>
                <h3>Inspection Type dan Detail</h3>
                <p>Master menentukan jenis inspeksi, Section yang terkait, detail objek/lokasi, status aktif, serta Schedule Time jika inspeksi memiliki jadwal. Schedule Time dapat berisi beberapa slot yang dipisahkan titik koma. Pastikan jadwal dan pasangan Type / Detail sesuai dengan operasional sebenarnya.</p>
                <h3>Inspection Template</h3>
                <ul>
                    <li>Gunakan <strong>Template Name</strong> dan Description untuk menjelaskan tujuan template.</li>
                    <li>Tambahkan Category dan Item sesuai urutan pemeriksaan.</li>
                    <li>Pilih Item Type yang sesuai, misalnya GROUP atau OPTION, dan tentukan status opsi yang dibutuhkan.</li>
                    <li>Atur apakah Remark atau Value wajib diisi, satuan, nilai minimum/maksimum, jumlah desimal, dan toleransi bila relevan.</li>
                    <li>Atur persyaratan foto serta Summary mengikuti kebutuhan proses.</li>
                    <li>Gunakan Preview untuk memeriksa bentuk checklist sebelum menyimpan perubahan.</li>
                </ul>
                <p>Hindari mengubah template yang sedang dipakai tanpa memahami dampaknya terhadap inspeksi baru dan versi template. Periksa kembali template melalui Preview sebelum digunakan.</p>
                <h3>Inspection Point / Map</h3>
                <p>Untuk workflow berbasis peta, pengaturan Inspection Point dapat mencakup posisi koordinat, marker shape, dan jalur/denah. Gunakan fungsi Undo / Redo, Fit, dan Clear Coordinate sesuai kebutuhan. Pastikan posisi point sudah benar sebelum dipakai Staff.</p>
                <h3>Inspection Email Setup</h3>
                <p>Konfigurasi email digunakan untuk menentukan penerima SPV dan Chief sesuai jenis workflow dan Section. Perubahan penerima harus mengikuti struktur approval organisasi dan alamat email yang valid.</p>
                <div class="help-callout help-callout-warning"><i class="bi bi-exclamation-triangle-fill"></i><div><strong>Perubahan konfigurasi berdampak ke pengguna.</strong><br />Lakukan perubahan master, template, peta, dan penerima email hanya dengan kewenangan yang sesuai. Setelah perubahan, uji pilihan Type / Detail / Template dan alur transaksi yang terkait.</div></div>
            </article>

            <article class="help-article" id="help-workorder" data-help-category="modules">
                <div class="help-article-kicker">09 · MODUL OPERASIONAL</div>
                <h2>Work Orders</h2>
                <p>Modul Work Orders digunakan untuk melihat dan menjalankan pekerjaan sesuai akses akun. Dashboard dan menu dapat menyediakan jalur berbeda untuk pekerjaan Staff dan approval.</p>
                <ul>
                    <li>Gunakan daftar Work Orders untuk menemukan nomor WO dan membuka detail pekerjaan.</li>
                    <li>Periksa informasi pekerjaan dan parameter yang ditampilkan sebelum mengisi hasil.</li>
                    <li>Isi data aktual dan catatan sesuai instruksi pada WO. Jangan mengubah nilai teknis berdasarkan perkiraan.</li>
                    <li>Untuk akun approver, buka daftar approval dan periksa hasil sebelum mengambil tindakan.</li>
                </ul>
                <p>Daftar dan tindakan yang tersedia dapat berbeda menurut authorization serta konfigurasi Company / Location.</p>
            </article>

            <article class="help-article" id="help-dailylog" data-help-category="modules">
                <div class="help-article-kicker">10 · MODUL OPERASIONAL</div>
                <h2>Daily Log Employee</h2>
                <p>Daily Log Employee digunakan untuk mencatat aktivitas atau pekerjaan karyawan.</p>
                <ol class="help-steps">
                    <li>Pilih Tanggal Mulai dan Jam Mulai.</li>
                    <li>Pilih Tanggal Selesai dan Jam Selesai.</li>
                    <li>Isi Aktivitas / Pekerjaan dengan uraian yang jelas.</li>
                    <li>Periksa Status dan simpan catatan sesuai alur pada halaman.</li>
                    <li>Jika ada kesalahan, gunakan tindakan koreksi yang tersedia dan pastikan catatan yang dihapus memang tidak diperlukan.</li>
                </ol>
                <p>Gunakan waktu aktual dan uraian yang dapat dipahami supervisor. Jangan mengisi rentang waktu yang tidak mencerminkan aktivitas sebenarnya.</p>
            </article>

            <article class="help-article" id="help-meter" data-help-category="modules">
                <div class="help-article-kicker">11 · METER READING</div>
                <h2>Meter Reading – Electricity, Water & Gas</h2>
                <p>Meter Reading menampilkan meter berdasarkan Period dan layanan yang dipilih. Jenis layanan yang tersedia dapat meliputi Electricity (ELC), Water (WTR), dan Gas (GAS).</p>
                <h3>Melakukan pembacaan</h3>
                <ol class="help-steps">
                    <li>Pilih Period dan cari Meter Number atau Tenant.</li>
                    <li>Buka meter yang akan dibaca dan periksa Meter Information, Previous Reading, serta tanggal pencatatannya.</li>
                    <li>Masukkan Current Reading pada field yang tersedia. Beberapa meter memiliki input LWBP dan WBP; meter lain hanya memiliki satu nilai.</li>
                    <li>Periksa Raw Usage dan Actual Usage (setelah dikalikan Factor).</li>
                    <li>Isi Remark bila diperlukan dan ambil foto BEFORE / AFTER sebagai dokumentasi.</li>
                    <li>Simpan transaksi dan jalankan Sync jika transaksi masih berstatus menunggu pengiriman.</li>
                </ol>
                <h3>Possible Rollover</h3>
                <p>Jika Current Reading lebih rendah daripada Previous Reading, aplikasi dapat menampilkan peringatan Possible Rollover. Periksa angka meter secara langsung. Pilih <strong>No, Fix Entry</strong> bila input salah, atau konfirmasi rollover hanya bila memang benar terjadi rollover meter.</p>
                <h3>Status daftar</h3>
                <ul>
                    <li><strong>NEW:</strong> catatan baru.</li>
                    <li><strong>DRAFT:</strong> catatan tersimpan sebagai draft.</li>
                    <li><strong>SYNCED:</strong> catatan sudah tersinkron ke server.</li>
                    <li><strong>ERROR:</strong> catatan mengalami kegagalan yang perlu diperiksa.</li>
                </ul>
            </article>

            <article class="help-article" id="help-special" data-help-category="modules">
                <div class="help-article-kicker">12 · MODUL INSPEKSI KHUSUS</div>
                <h2>Lighting Inspection & Parking Inspection</h2>
                <h3>Lighting Inspection</h3>
                <p>Gunakan halaman Inspeksi Lampu untuk memeriksa titik lampu yang ditugaskan. Tentukan kondisi ON / OFF, isi catatan bila diperlukan, dan lampirkan foto bukti sesuai instruksi halaman. Periksa kembali daftar lampu yang belum diperiksa sebelum menyelesaikan proses.</p>
                <h3>Parking Inspection</h3>
                <p>Parking Inspection berjalan berdasarkan tanggal, shift, dan lantai. Gunakan peta interaktif atau pencarian Slot / No Polisi untuk membuka slot kendaraan.</p>
                <ul>
                    <li>Periksa No Polisi, Jenis, Pintu, Body, dan Roda sesuai field yang ditampilkan.</li>
                    <li>Isi kondisi body dan roda dengan benar. Foto kerusakan diwajibkan bila kondisi Body Baret atau Roda Kempes dipilih.</li>
                    <li>Foto kendaraan / overview dapat digunakan sebagai dokumentasi tambahan.</li>
                    <li>Slot kosong tidak perlu dibuatkan transaksi inspeksi kendaraan.</li>
                    <li>Gunakan konfirmasi approval hanya setelah cakupan lantai dan shift yang dipilih sudah diperiksa.</li>
                </ul>
            </article>

            <article class="help-article" id="help-profile" data-help-category="basics">
                <div class="help-article-kicker">13 · PENGATURAN AKUN</div>
                <h2>Profile & Settings</h2>
                <p>Buka Profile Settings dari menu profil di top bar untuk melihat atau mengubah informasi yang diizinkan.</p>
                <ul>
                    <li><strong>Full Name, Email Address, Phone Number:</strong> periksa dan perbarui informasi kontak bila field dapat diedit.</li>
                    <li><strong>Section ID dan ProfitCenter:</strong> informasi penempatan kerja. Perubahan data organisasi harus mengikuti prosedur administrator.</li>
                    <li><strong>Personal Photo:</strong> unggah foto profil bila diperlukan.</li>
                    <li><strong>Password:</strong> isi Current Password, New Password, dan Confirm New Password bila ingin mengganti password.</li>
                    <li><strong>Theme Appearance:</strong> pilih Light atau Dark, lalu simpan perubahan.</li>
                </ul>
            </article>

            <article class="help-article" id="help-faq" data-help-category="basics">
                <div class="help-article-kicker">14 · FAQ & TROUBLESHOOTING</div>
                <h2>Pertanyaan yang sering muncul</h2>
                <details class="help-faq" open>
                    <summary>Inspection Type atau Detail tidak muncul?</summary>
                    <p>Pastikan Company / Location aktif sudah benar, Section akun sesuai, serta master Type dan Detail berstatus aktif. Periksa juga apakah template dan konfigurasi Section memang mengizinkan kombinasi tersebut.</p>
                </details>
                <details class="help-faq">
                    <summary>Tombol Start Inspection belum aktif?</summary>
                    <p>Lengkapi pilihan Inspection Type, Template, Detail, dan Schedule Time bila tersedia. Untuk detail Tenant, pilih Tenant serta Suite No. Untuk mode Exception, pilih Exception Reason terlebih dahulu.</p>
                </details>
                <details class="help-faq">
                    <summary>Checklist tidak bisa dibuka atau Submit ditolak?</summary>
                    <p>Periksa persyaratan foto BEFORE / AFTER dari Template Version, item checklist wajib, Final Inspection Summary, Exception Reason, dan Follow Up bila direkomendasikan. Aplikasi menampilkan pesan validasi untuk bagian yang harus dilengkapi.</p>
                </details>
                <details class="help-faq">
                    <summary>Inspeksi sudah dilakukan, tetapi masih muncul di Outstanding Inspection?</summary>
                    <p>Pastikan transaksi sudah berhasil Sync ke server, statusnya DONE, tanggalnya benar, dan Section, Type, Detail, serta Schedule Time sama persis dengan jadwal master. Outstanding Inspection adalah monitor jadwal, bukan daftar approval.</p>
                </details>
                <details class="help-faq">
                    <summary>Kenapa transaksi masih Pending Sync?</summary>
                    <p>Periksa koneksi internet, login dengan akun pemilik transaksi, lalu jalankan Sync kembali. Baca pesan error bila pengiriman gagal. Jangan hapus data browser selama masih ada data lokal yang belum berhasil dikirim.</p>
                </details>
                <details class="help-faq">
                    <summary>Kenapa menu atau data berbeda dengan rekan kerja?</summary>
                    <p>Menu dan data dibatasi oleh authorization, Company / Location, Section, Profit Center, dan peran pengguna. Hubungi administrator bila hak akses atau penempatan organisasi perlu diperbaiki.</p>
                </details>
                <details class="help-faq">
                    <summary>Kenapa laporan Preview belum tersedia?</summary>
                    <p>Pastikan transaksi sudah dipilih dan filter yang digunakan benar. Untuk laporan batch Chief, gunakan tindakan Preview Reports atau Repair Reports bila tersedia. Jika masih gagal, catat nomor batch dan pesan aplikasi untuk diteruskan ke administrator.</p>
                </details>
                <details class="help-faq">
                    <summary>Bagaimana menyimpan panduan ini menjadi PDF?</summary>
                    <p>Tekan tombol Print / Save PDF di bagian atas halaman, lalu pilih Save as PDF pada dialog print browser. Bagian navigasi dan kontrol pencarian tidak ikut dicetak.</p>
                </details>
            </article>

            <div id="helpNoResults" class="help-empty d-none">
                <i class="bi bi-search"></i>
                <h3>Panduan tidak ditemukan</h3>
                <p>Coba kata kunci lain atau pilih kategori Semua.</p>
            </div>
            <div class="help-endnote"><i class="bi bi-journal-check me-1"></i>Panduan ini menjelaskan alur umum. Hak akses, field, dan tindakan yang tersedia tetap mengikuti konfigurasi Company / Location dan akun yang digunakan.</div>
        </div>
    </div>
</main>
<script type="text/javascript" src="../JSCus/help.js"></script>
</asp:Content>
