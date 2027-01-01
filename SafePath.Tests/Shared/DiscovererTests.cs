// Copyright (c) 2026 Static Codes (git@staticcodes.dev)
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in
// all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.Reflection;
using Xunit;
using Xunit.Sdk;

namespace SafePath.Tests.Shared;

/// <summary>
/// Xunit locates a TestDiscoverer by a provided string.
/// If this string cannot be resolved, PlatformFactAttribute becomes uncallable, and all tests marked with this attribute will be skipped.
/// This uses a plain <see cref="FactAttribute"/>, to prevent skipping, if a regression occurs.
/// </summary>
public sealed class DiscovererTests
{
    [Fact]
    public void PlatformFact_Discoverer_Exists_Under_The_Name_Given_To_Xunit()
    {
        var arguments = typeof(PlatformFactAttribute).GetCustomAttributesData()
            .Single(a => a.AttributeType == typeof(XunitTestCaseDiscovererAttribute))
            .ConstructorArguments;

        var assembly = Assembly.Load((string)arguments[1].Value!);

        Assert.Equal(typeof(PlatformFactDiscoverer), assembly.GetType((string)arguments[0].Value!));
    }
}
