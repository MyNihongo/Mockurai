namespace MyNihongo.Mockurai.Abstractions.Tests.Comparison.EquivalencyComparerTests;

public sealed class EquivalentIgnoreShould
{
	[Fact]
	public void IgnoreProperty()
	{
		var input1 = new Parent { Name = "name", Number = 1 };
		var input2 = new Parent { Name = "name", Number = 2 };

		var actual = Compare(input1, input2, static x => x.Ignore(y => y.Number));

		Assert.Empty(actual.Entries);
	}

	[Fact]
	public void IgnoreMultipleProperties()
	{
		var input1 = new Parent { Name = "name1", Number = 1 };
		var input2 = new Parent { Name = "name2", Number = 2 };

		var actual = Compare(input1, input2, static x => x.Ignore(y => y.Number).Ignore(y => y.Name));

		Assert.Empty(actual.Entries);
	}

	[Fact]
	public void ReportNotIgnoredProperty()
	{
		var input1 = new Parent { Name = "name1", Number = 1 };
		var input2 = new Parent { Name = "name2", Number = 2 };

		var actual = Compare(input1, input2, static x => x.Ignore(y => y.Number));

		var expected = new ComparisonResult.Entry[]
		{
			new("Name", "\"name1\"", "\"name2\""),
		};
		Assert.Equivalent(expected, actual.Entries);
	}

	[Fact]
	public void IgnoreField()
	{
		var input1 = new Parent { Name = "name", Field = 1 };
		var input2 = new Parent { Name = "name", Field = 2 };

		Assert.NotEmpty(EquivalencyComparer<Parent>.Default.Equivalent(input1, input2).Entries);

		var actual = Compare(input1, input2, static x => x.Ignore(y => y.Field));
		Assert.Empty(actual.Entries);
	}

	[Fact]
	public void IgnoreWholeNestedObject()
	{
		var input1 = new Parent { Name = "name", Child = new Child { Value = "1", Number = 1 } };
		var input2 = new Parent { Name = "name", Child = new Child { Value = "2", Number = 2 } };

		var actual = Compare(input1, input2, static x => x.Ignore(y => y.Child));

		Assert.Empty(actual.Entries);
	}

	[Fact]
	public void IgnoreNestedProperty()
	{
		var input1 = new Parent { Name = "name", Child = new Child { Value = "1", Number = 1 } };
		var input2 = new Parent { Name = "name", Child = new Child { Value = "2", Number = 1 } };

		var actual = Compare(input1, input2, static x => x.Ignore(y => y.Child!.Value));
		Assert.Empty(actual.Entries);

		input2.Child.Number = 2;
		actual = Compare(input1, input2, static x => x.Ignore(y => y.Child!.Value));

		var expected = new ComparisonResult.Entry[]
		{
			new("Child.Number", "1", "2"),
		};
		Assert.Equivalent(expected, actual.Entries);
	}

	[Fact]
	public void IgnorePropertyOfRecord()
	{
		var input1 = new ParentRecord("name", 1, new ChildRecord("1", 1));
		var input2 = new ParentRecord("name", 2, new ChildRecord("1", 1));

		var actual = Compare(input1, input2, static x => x.Ignore(y => y.Number));

		Assert.Empty(actual.Entries);
	}

	[Fact]
	public void IgnoreNestedPropertyOfRecord()
	{
		var input1 = new ParentRecord("name", 1, new ChildRecord("1", 1));
		var input2 = new ParentRecord("name", 1, new ChildRecord("2", 1));

		var actual = Compare(input1, input2, static x => x.Ignore(y => y.Child.Value));
		Assert.Empty(actual.Entries);

		input2 = input2 with { Child = new ChildRecord("2", 2) };
		actual = Compare(input1, input2, static x => x.Ignore(y => y.Child.Value));

		var expected = new ComparisonResult.Entry[]
		{
			new("Child.Number", "1", "2"),
		};
		Assert.Equivalent(expected, actual.Entries);
	}

	[Fact]
	public void CompareNotIgnoredRecordByEquality()
	{
		var input1 = new ParentRecord("name", 1, new ChildRecord("1", 1));
		var input2 = new ParentRecord("name", 2, new ChildRecord("2", 1));

		var actual = Compare(input1, input2, static x => x.Ignore(y => y.Number));

		Assert.Single(actual.Entries);
		Assert.Equal("Child", actual.Entries.Single().Path);
	}

	[Fact]
	public void IgnoreWholeCollection()
	{
		var input1 = new Parent { Name = "name", Children = [new Child { Value = "1" }] };
		var input2 = new Parent { Name = "name", Children = [new Child { Value = "2" }, new Child { Value = "3" }] };

		var actual = Compare(input1, input2, static x => x.Ignore(y => y.Children));

		Assert.Empty(actual.Entries);
	}

	[Fact]
	public void IgnorePropertyOfCollectionElements()
	{
		var input1 = new Parent { Name = "name", Children = [new Child { Value = "1", Number = 1 }, new Child { Value = "2", Number = 2 }] };
		var input2 = new Parent { Name = "name", Children = [new Child { Value = "3", Number = 1 }, new Child { Value = "4", Number = 3 }] };

		var actual = Compare(input1, input2, static x => x.Ignore(y => y.Children.Select(z => z.Value)));

		var expected = new ComparisonResult.Entry[]
		{
			new("Children[1].Number", "2", "3"),
		};
		Assert.Equivalent(expected, actual.Entries);
	}

	[Fact]
	public void IgnorePropertyOfRecordCollectionElements()
	{
		ChildRecord[] input1 = [new("1", 1), new("2", 2)];
		ChildRecord[] input2 = [new("3", 1), new("4", 2)];

		var actual = Compare(input1, input2, static x => x.Ignore(y => y.Select(z => z.Value)));

		Assert.Empty(actual.Entries);
	}

	[Fact]
	public void NotIgnoreMemberWithSamePrefix()
	{
		var input1 = new Parent { Name = "name1", NameSuffix = "1" };
		var input2 = new Parent { Name = "name2", NameSuffix = "2" };

		var actual = Compare(input1, input2, static x => x.Ignore(y => y.Name));

		var expected = new ComparisonResult.Entry[]
		{
			new("NameSuffix", "\"1\"", "\"2\""),
		};
		Assert.Equivalent(expected, actual.Entries);
	}

	[Fact]
	public void ThrowIfNotMemberAccess()
	{
		var actual = () => Compare(new Parent { Name = "name" }, new Parent { Name = "name" }, static x => x.Ignore(y => y.Name.ToUpper()));

		Assert.Throws<ArgumentException>(actual);
	}

	[Fact]
	public void ThrowIfIgnoresItself()
	{
		var actual = () => Compare(new Parent { Name = "name" }, new Parent { Name = "name" }, static x => x.Ignore(y => y));

		Assert.Throws<ArgumentException>(actual);
	}

	[Fact]
	public void MatchItEquivalentWithIgnoredProperty()
	{
		var setup = It<Parent>.Equivalent(new Parent { Name = "name", Number = 1 }, static x => x.Ignore(y => y.Number)).ValueSetup;

		Assert.True(setup.Check(new Parent { Name = "name", Number = 2 }));
		Assert.False(setup.Check(new Parent { Name = "name2", Number = 1 }));
	}

	[Fact]
	public void MatchItInEquivalentWithIgnoredProperty()
	{
		var setup = ItIn<Parent>.Equivalent(new Parent { Name = "name", Number = 1 }, static x => x.Ignore(y => y.Number)).ValueSetup;

		Assert.True(setup.Check(new Parent { Name = "name", Number = 2 }));
	}

	[Fact]
	public void NotEqualSetupsWithDifferentIgnoredMembers()
	{
		var value = new Parent { Name = "name", Number = 1 };

		var setup1 = It<Parent>.Equivalent(value, static x => x.Ignore(y => y.Number)).ValueSetup;
		var setup2 = It<Parent>.Equivalent(value, static x => x.Ignore(y => y.Name)).ValueSetup;
		var setup3 = It<Parent>.Equivalent(value, static x => x.Ignore(y => y.Number)).ValueSetup;

		Assert.NotEqual(setup1, setup2);
		Assert.Equal(setup1, setup3);
	}

	private static ComparisonResult Compare<T>(T input1, T input2, Func<EquivalencyOptions<T>, EquivalencyOptions<T>> options)
	{
		var setup = It<T>.Equivalent(input1, options).ValueSetup;
		setup.Check(input2, out var result);

		Assert.NotNull(result);
		return result;
	}

	public sealed class Parent
	{
		public int Field;

		public required string Name { get; init; }

		public string? NameSuffix { get; init; }

		public int Number { get; init; }

		public Child? Child { get; init; }

		public List<Child> Children { get; init; } = [];
	}

	public sealed class Child
	{
		public string? Value { get; init; }

		public int Number { get; set; }
	}

	public sealed record ParentRecord(string Name, int Number, ChildRecord Child);

	public sealed record ChildRecord(string Value, int Number);
}
