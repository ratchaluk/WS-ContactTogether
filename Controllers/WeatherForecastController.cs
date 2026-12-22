using Microsoft.AspNetCore.Mvc;

namespace ContactTogetherApi.Controllers;

[ApiController]
[Route("[controller]")]
public class WeatherForecastController : ControllerBase
{
    private static readonly string[] Summaries =
    [
        "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
    ];

    [HttpGet(Name = "GetWeatherForecast")]
    [EndpointSummary("(ไม่ได้ใช้) โค้ดตัวอย่างจาก template รอลบ")]
    [EndpointDescription("คืนพยากรณ์อากาศสุ่ม 5 วัน เป็นโค้ดตัวอย่างที่ติดมากับ template ของ ASP.NET Core ไม่เกี่ยวกับระบบ ห้ามใช้")]
    public IEnumerable<WeatherForecast> Get()
    {
        return Enumerable.Range(1, 5).Select(index => new WeatherForecast
        {
            Date = DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
            TemperatureC = Random.Shared.Next(-20, 55),
            Summary = Summaries[Random.Shared.Next(Summaries.Length)]
        })
        .ToArray();
    }
}
