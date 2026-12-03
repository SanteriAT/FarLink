using System.Runtime.ExceptionServices;

namespace Etayhteys.Core;

/// <summary>
/// Suorittaa työn säikeistöllä niin, ettei kutsuva säie itse tee osaa siitä (toisin kuin Parallel.For).
/// Kaappaussäikeen pitää pysyä vapaana ikkunoista: WPF:n kuvaoliot (JPEG-pakkaus) luovat säikeeseen
/// Dispatcherin ja sen piilotetun viesti-ikkunan, jonka jälkeen Windows ei enää anna siirtää säiettä
/// toiselle työpöydälle (SetThreadDesktop). Silloin kirjautumisen jälkeen tai UAC-kehotteessa kuva jäisi
/// mustaksi tai jumiin, koska kaappaus jäisi edelliselle työpöydälle.
/// </summary>
public static class OffThread
{
    /// <summary>Kuten Parallel.For(0, count, body), mutta body ajetaan aina säikeistön säikeissä.</summary>
    public static void For(int count, Action<int> body)
    {
        if (count <= 0) return;
        using var done = new CountdownEvent(count);
        Exception? error = null;
        for (int i = 0; i < count; i++)
        {
            int index = i;
            ThreadPool.UnsafeQueueUserWorkItem(_ =>
            {
                try { body(index); }
                catch (Exception e) { Interlocked.CompareExchange(ref error, e, null); }
                finally { done.Signal(); }
            }, null);
        }
        done.Wait();
        if (error != null) ExceptionDispatchInfo.Throw(error);
    }

    /// <summary>Ajaa funktion säikeistössä ja odottaa tuloksen.</summary>
    public static T Run<T>(Func<T> f)
    {
        T result = default!;
        For(1, _ => result = f());
        return result;
    }
}
