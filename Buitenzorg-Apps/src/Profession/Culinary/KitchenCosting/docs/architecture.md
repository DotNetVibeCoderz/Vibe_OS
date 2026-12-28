# Arsitektur

Core/Kitchen.cs menghitung HPP dari jumlah gram per bahan dikali harga per kg dibagi 1000. HPP dibulatkan sekali ke rupiah terdekat sebelum dikalikan jumlah porsi. Food cost adalah persentase HPP terhadap harga jual. Margin bahan adalah 100% dikurangi persentase tersebut.

UI/DeskView.cs menangani keyboard, tema, dan navigasi. UI/KitchenView.cs menampilkan kebutuhan bahan, saldo stok, dan antrean hingga 64 tiket aktif.

KITCHEN.DB di /disk/APPDATA/KITCHENCOSTING berisi tabel recipe, ingredients, dan orders. Setiap tiket menyimpan nama, harga dan biaya per porsi saat dipesan. Stok berkurang sekali saat tiket dibuat. Perubahan status tidak memotong stok lagi. Kegagalan penulisan tiket mengembalikan stok dan antrean di memori.
