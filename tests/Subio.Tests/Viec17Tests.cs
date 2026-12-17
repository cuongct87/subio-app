using Subio.Core.Display;
using Xunit;

namespace Subio.Tests;

/// <summary>Việc 17: mặc định mới Chữ viền đen + Vàng (không nền mờ), chuyển đổi người dùng cũ, viền dày hơn.</summary>
public sealed class Viec17Tests
{
    [Fact]
    public void MacDinhMoi_ChuVienDenMauVangCoNhoKhongNenMo()
    {
        Assert.Equal(SubtitleStyleKind.Outline, SubtitleLook.DefaultStyle);
        Assert.Equal(SubtitleTextColor.Yellow, SubtitleLook.DefaultColor);
        Assert.Equal(SubtitleTextSize.Small, SubtitleLook.DefaultSize);
        Assert.Equal(2, SubtitleLook.LookVersion);

        // Chữ viền đen: có viền, nền hoàn toàn trong suốt (không nền mờ), không dùng màu Tự động (không nhảy màu)
        Assert.True(SubtitleLook.HasOutline(SubtitleLook.DefaultStyle));
        Assert.Equal(0u, SubtitleLook.FrameBackground(SubtitleLook.DefaultStyle));
        Assert.False(SubtitleLook.UsesAutoColor(SubtitleLook.DefaultStyle, SubtitleLook.DefaultColor));
        Assert.Equal(0xFFFFE600u, SubtitleLook.TextColor(SubtitleLook.DefaultColor));

        // Viền 2 lớp dày hơn bản cũ (1 lớp blur 4)
        Assert.True(SubtitleLook.OutlineInnerBlur > 0);
        Assert.True(SubtitleLook.OutlineOuterBlur > 4.0);
    }

    [Fact]
    public void ChuyenDoiNguoiDungCu_DungMacDinhCuThiLenChuVangVienDen()
    {
        // Người dùng v1 vẫn đang để đúng mặc định cũ (Chữ trơn + Tự động) → lên Chữ viền đen + Vàng
        var v1Default = SubtitleLook.MigrateLook(1, SubtitleStyleKind.Plain, SubtitleTextColor.Auto);
        Assert.Equal((SubtitleStyleKind.Outline, SubtitleTextColor.Yellow), v1Default);

        // Người dùng v0 cũ hơn nữa vẫn để mặc định gốc (Chữ trơn + Trắng) → cũng lên Chữ viền đen + Vàng
        var v0Default = SubtitleLook.MigrateLook(0, SubtitleStyleKind.Plain, SubtitleTextColor.White);
        Assert.Equal((SubtitleStyleKind.Outline, SubtitleTextColor.Yellow), v0Default);
    }

    [Theory]
    [InlineData(1, SubtitleStyleKind.Plain, SubtitleTextColor.White)]    // Tự chọn Chữ trơn + Trắng
    [InlineData(1, SubtitleStyleKind.Outline, SubtitleTextColor.White)]  // Tự chọn Viền đen + Trắng
    [InlineData(1, SubtitleStyleKind.Outline, SubtitleTextColor.Yellow)] // Đã tự chọn Viền đen + Vàng
    [InlineData(1, SubtitleStyleKind.Dim, SubtitleTextColor.Auto)]       // Tự chọn Nền mờ
    [InlineData(1, SubtitleStyleKind.Black, SubtitleTextColor.Yellow)]   // Tự chọn Nền đen
    [InlineData(0, SubtitleStyleKind.Plain, SubtitleTextColor.Yellow)]   // v0 đã tự chọn Vàng
    [InlineData(2, SubtitleStyleKind.Plain, SubtitleTextColor.Auto)]     // Đã lên v2 và chủ động chọn lại Chữ trơn + Tự động
    public void ChuyenDoiNguoiDungCu_DaChonKieuKhacThiGiuNguyen(int version, SubtitleStyleKind style, SubtitleTextColor color)
    {
        var actual = SubtitleLook.MigrateLook(version, style, color);
        Assert.Equal((style, color), actual);
    }
}
