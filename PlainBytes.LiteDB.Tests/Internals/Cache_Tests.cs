using System;
using System.Linq;
using System.Collections.Generic;
using AwesomeAssertions;
using PlainBytes.LiteDB.Engine;
using Xunit;

namespace PlainBytes.LiteDB.Internals
{
    public class Cache_Tests
    {
        [Fact]
        public void Cache_Concurrent_Miss_Of_Same_Page_Does_Not_Leak_Pages()
        {
            // regression: when two threads load the same missing page at the same time, the page loaded by the
            // losing thread was never returned to the free list
            var m = new MemoryCache(new int[] { 10 });

            using var barrier = new System.Threading.Barrier(2);

            // both threads are inside the factory (both missed the cache) before any of them adds the page
            void Load(long position, BufferSlice buffer) => barrier.SignalAndWait(TimeSpan.FromSeconds(10));

            var t1 = System.Threading.Tasks.Task.Run(() => m.GetReadablePage(0, FileOrigin.Data, Load));
            var t2 = System.Threading.Tasks.Task.Run(() => m.GetReadablePage(0, FileOrigin.Data, Load));

            var p1 = t1.Result;
            var p2 = t2.Result;

            // same cached instance for both readers
            p1.Should().BeSameAs(p2);
            p1.ShareCounter.Should().Be(2);

            p1.Release();
            p2.Release();

            // every page is either readable (1) or free: nothing leaked as "writable"
            m.WritablePages.Should().Be(0);
            m.FreePages.Should().Be(m.ExtendPages - 1);
        }

        [Fact]
        public void Cache_Read_Write()
        {
            var m = new MemoryCache(new int[] { 10 });

            m.PagesInUse.Should().Be(0);

            var p0 = m.NewPage();

            // new pages are writable
            (p0.ShareCounter).Should().Be(-1);

            // simulate write operation on page
            p0.Origin = FileOrigin.Log;
            p0.Position = 0;
            p0.Write(123, 10);

            m.WritablePages.Should().Be(1);

            var readable = m.TryMoveToReadable(p0);

            // now, page are readable
            readable.Should().BeTrue();
            p0.ShareCounter.Should().Be(0);

            // now get same page again
            var p1 = m.GetReadablePage(0, FileOrigin.Log, (p, s) => { });

            p1.ReadInt32(10).Should().Be(123);
            p1.ShareCounter.Should().Be(1);

            // let's read again (must return same instance but increment share counter)
            var p2 = m.GetReadablePage(0, FileOrigin.Log, (p, s) => { });

            p1.Should().Be(p2);

            p2.ShareCounter.Should().Be(2);

            // releasing first
            p1.Release();

            p2.ShareCounter.Should().Be(1);

            // releasing second
            p2.Release();

            m.PagesInUse.Should().Be(0);

            p0.ShareCounter.Should().Be(0);
            p1.ShareCounter.Should().Be(0);
            p2.ShareCounter.Should().Be(0);
        }

        [Fact]
        public void Cache_Extends()
        {
            var m = new MemoryCache(new int[] { 10 });
            var pos = 0;

            // in ctor, memory cache create only 1 memory segment
            m.ExtendSegments.Should().Be(1);

            var pages = new List<PageBuffer>();

            // request 17 pages to write in disk
            for (var i = 0; i < 17; i++)
            {
                pages.Add(m.NewPage());
            }

            m.ExtendSegments.Should().Be(2);

            // release 5 pages (this pages will be in readable-list)
            foreach (var p in pages.Take(5))
            {
                // simulate write
                p.Origin = FileOrigin.Log;
                p.Position = ++pos;

                m.TryMoveToReadable(p);
            }

            // checks if still 2 segments in memory (segments never decrease)
            m.ExtendSegments.Should().Be(2);

            // but only 3 free pages
            m.FreePages.Should().Be(3);

            // now, request new 5 pages to write
            for (var i = 0; i < 5; i++)
            {
                pages.Add(m.NewPage());
            }

            // extends must be increase
            m.ExtendSegments.Should().Be(3);

            // but if I release more than 10 pages, now I will re-use old pages
            foreach (var p in pages.Where(x => x.ShareCounter == -1).Take(10))
            {
                // simulate write
                p.Origin = FileOrigin.Log;
                p.Position = ++pos;

                m.TryMoveToReadable(p);
            }

            m.WritablePages.Should().Be(7);
            m.FreePages.Should().Be(8);

            // now, if I request for 10 pages, all pages will be reused (no segment extend)
            for (var i = 0; i < 10; i++)
            {
                pages.Add(m.NewPage());
            }

            // keep same extends
            m.ExtendSegments.Should().Be(3);

            // discard all pages
            PageBuffer pw;

            while ((pw = pages.FirstOrDefault(x => x.ShareCounter == -1)) != null)
            {
                m.DiscardPage(pw);
            }
        }

        [Fact]
        public void Cache_UniqueIDNumbering()
        {
            // Test case when second segment size is smaller than first
            int[] segmentSizes = { 5, 3 };
            ConsumeNewPages(segmentSizes);

            // Test default database segment sizes
            segmentSizes = Constants.MEMORY_SEGMENT_SIZES;
            ConsumeNewPages(segmentSizes);

            // Test random memory segment sizes
            Random rnd = new Random(DateTime.Now.Millisecond);
            segmentSizes = new int[rnd.Next(3, 12)];
            for (int i = 0; i < segmentSizes.Length; i++)
            {
                segmentSizes[i] = rnd.Next(1, 1000);
            }
            ConsumeNewPages(segmentSizes);
        }

        private void ConsumeNewPages(int[] segmentSizes)
        {
            var m = new MemoryCache(segmentSizes);

            // Test some additional segments using last segment size more than once
            var totalSegments = segmentSizes.Sum() + 10;
            for (int i = 1; i <= totalSegments; i++)
            {
                PageBuffer p = m.NewPage();
                p.UniqueID.Should().Be(i);

                // Set ShareCounter to 0 to proper disposal (not needed in this test)
                p.ShareCounter = 0;
            }
        }
    }
}