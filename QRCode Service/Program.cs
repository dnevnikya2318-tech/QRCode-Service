using Microsoft.AspNetCore.Mvc;
using QRCoder;
using SkiaSharp;
public partial class Program
{
    private static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Add services to the container.
        builder.Services.AddRazorPages();

        var app = builder.Build();

        // Configure the HTTP request pipeline.
        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/Error");
            // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
            app.UseHsts();
        }

        app.UseHttpsRedirection();

        app.UseRouting();

        app.UseAuthorization();

        // Health check endpoint
        app.MapGet("/api/health", () => Results.Ok());

        // QRcode generation endpoint
        app.MapGet("/api/qrcode", async (
            [FromQuery] string contents,
            [FromQuery] string? correction,
            [FromQuery] string? type,
            [FromQuery] int size = 250) =>
        {
            // Проверяем, что текст не пустой
            if (string.IsNullOrEmpty(contents))
            {
                return Results.BadRequest("Текст для QR-кода не указан");
            }
            // Если параметр correction не указан, устанавливаем значение по умолчанию L
            if (string.IsNullOrEmpty(correction))
            {
                correction = "L";
            }
            // Проверяем, что параметр correction соответствует L, M, Q или H
            if (correction.ToUpper() != "L" && correction.ToUpper() != "M" && correction.ToUpper() != "Q" && correction.ToUpper() != "H")
            {
                return Results.BadRequest("Параметр correction должен быть одним из следующих: L, M, Q, H");
            }
            // Проверяем, что размер находится в допустимом диапазоне (например, от 150 до 350 пикселей)
            if (size < 150 || size > 350)
            {
                return Results.BadRequest("Параметр size должен быть в диапазоне от 150 до 350 пикселей");
            }
            //Проверяем, что тип изображения указан, если нет - по умолчанию png
            if (string.IsNullOrEmpty(type))
            {
                type = "png";
            }
            // Проверяем, что тип изображения указан и соответствует png, jpg или gif
            if (type != "png" && type != "jpg" && type != "gif")
            {
                return Results.BadRequest("Параметр type должен быть одним из следующих: png, jpg, gif");
            }

            // Здесь логика генерации QR-кода в массив байт (byte[])
            var qrCodeBytes = GenerateQrCodeImageBytes(contents, correction, size, type);
            return Results.File(qrCodeBytes, $"image/{type}");
        });

        byte[] GenerateQrCodeImageBytes(string contents, string correction, int size, string type)
        {
            using (QRCodeGenerator qrGenerator = new QRCodeGenerator())
            {
                var ECCLevel = QRCodeGenerator.ECCLevel.L;
                switch (correction.ToUpper())
                {

                    case "L":
                        ECCLevel = QRCodeGenerator.ECCLevel.L;
                        break;
                    case "M":
                        ECCLevel = QRCodeGenerator.ECCLevel.M;
                        break;
                    case "Q":
                        ECCLevel = QRCodeGenerator.ECCLevel.Q;
                        break;
                    case "H":
                        ECCLevel = QRCodeGenerator.ECCLevel.H;
                        break;
                }

                using (var qrCodeData = qrGenerator.CreateQrCode(contents, ECCLevel))
                {
                    //Получаем матрицу модулей QR (черное/белое)
                    var moduleMatrix = qrCodeData.ModuleMatrix;
                    int modules = moduleMatrix.Count;
                    if (modules == 0) return Array.Empty<byte[]>().SelectMany(b => b).ToArray(); // защита от пустой матрицы

                    // Масштаб (float чтобы заполнить точный размер)
                    float scale = (float)size / modules;

                    // Создаём битмап и рисуем через SkiaSharp
                    using var bitmap = new SKBitmap(size, size, SKColorType.Rgba8888, SKAlphaType.Premul);
                    using var canvas = new SKCanvas(bitmap);
                    canvas.Clear(SKColors.White);

                    using var paint = new SKPaint
                    {
                        Style = SKPaintStyle.Fill,
                        Color = SKColors.Black,
                        IsAntialias = false
                    };

                    for (int y = 0; y < modules; y++)
                    {
                        var row = moduleMatrix[y];
                        for (int x = 0; x < modules; x++)
                        {
                            bool isDark = row[x];
                            if (isDark)
                            {
                                // Рисуем прямоугольник для модуля
                                var left = x * scale;
                                var top = y * scale;
                                var right = (x + 1) * scale;
                                var bottom = (y + 1) * scale;
                                var rect = new SKRect(left, top, right, bottom);
                                canvas.DrawRect(rect, paint);
                            }
                        }
                    }

                    canvas.Flush();

                    // Выбираем формат кодирования
                    SKEncodedImageFormat skFormat = SKEncodedImageFormat.Png;
                    int quality = 100;
                    switch (type)
                    {
                        case "png":
                            skFormat = SKEncodedImageFormat.Png;
                            break;
                        case "jpg":
                            skFormat = SKEncodedImageFormat.Jpeg;
                            break;
                        case "gif":
                            skFormat = SKEncodedImageFormat.Gif;
                            break;
                    }

                    using var img = SKImage.FromBitmap(bitmap);
                    using var data = img.Encode(skFormat, quality);
                    return data.ToArray();
                }
            }
        }



        app.MapStaticAssets();
        app.MapRazorPages()
           .WithStaticAssets();

        app.Run();
    }
}