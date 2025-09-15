using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace kraftvaerk.umbraco.headless.preview.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CustomPreviewApiController : Controller
{
    private readonly IMemoryCache _memoryCache;

    public CustomPreviewApiController(IMemoryCache memoryCache)
    {
        _memoryCache = memoryCache;
    }

    [HttpGet("check")]
    public IActionResult Check(string key, int id)
    {
        var userCacheKey = $"custom-preview-{id}";

        if (_memoryCache.TryGetValue(userCacheKey, out Guid secret))
        {
            if (Guid.TryParse(key, out var incoming) && incoming == secret)
            {
                _memoryCache.Remove(userCacheKey);

                var longTermKey = Guid.NewGuid();

                if (_memoryCache.TryGetValue("custom-preview-keys", out List<Guid>? keys))
                {
                    keys!.Add(longTermKey);
                }
                else
                {
                    keys = new List<Guid> { longTermKey };

                }
                _memoryCache.Set("custom-preview-keys", keys, TimeSpan.FromHours(1));
                return Ok(longTermKey);
            }

            return Unauthorized();
        }

        // Nothing in cache for this user (token expired or never issued)
        return Unauthorized();
    }
}
