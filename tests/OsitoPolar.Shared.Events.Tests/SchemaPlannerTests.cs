using OsitoPolar.Shared.Schema;
using Xunit;

namespace OsitoPolar.Shared.Events.Tests;

public class SchemaPlannerTests
{
    private static SchemaSnapshot Snap(Action<SchemaSnapshot> build)
    {
        var s = new SchemaSnapshot();
        build(s);
        return s;
    }

    [Fact]
    public void Identical_schema_needs_nothing()
    {
        var model = Snap(s => { s.AddTable("users", "id", "name"); s.AddIndex("users", "ix_users_name", false, "name"); });
        var actual = Snap(s => { s.AddTable("users", "id", "name"); s.AddIndex("users", "ix_users_name", false, "name"); });
        Assert.True(SchemaPlanner.Plan(model, actual).IsEmpty);
    }

    [Fact]
    public void Missing_table_is_created_with_all_its_indexes()
    {
        var model = Snap(s => { s.AddTable("users", "id"); s.AddTable("processed_messages", "id", "consumer", "message_key");
            s.AddIndex("processed_messages", "ux_pm", true, "consumer", "message_key"); });
        var actual = Snap(s => s.AddTable("users", "id"));
        var plan = SchemaPlanner.Plan(model, actual);
        Assert.Equal(new[] { "processed_messages" }, plan.TablesToCreate);
        Assert.Empty(plan.ColumnsToAdd);
        Assert.Single(plan.IndexesToCreate);
    }

    [Fact]
    public void Missing_column_on_existing_table_is_added_and_tables_stay_untouched()
    {
        var model = Snap(s => s.AddTable("users", "id", "two_factor_setup_pending"));
        var actual = Snap(s => s.AddTable("users", "id"));
        var plan = SchemaPlanner.Plan(model, actual);
        Assert.Empty(plan.TablesToCreate);
        Assert.Equal(new[] { ("users", "two_factor_setup_pending") }, plan.ColumnsToAdd);
    }

    [Fact]
    public void Names_are_compared_case_insensitively()
    {
        var model = Snap(s => s.AddTable("Users", "Id", "Name"));
        var actual = Snap(s => s.AddTable("users", "id", "name"));
        Assert.True(SchemaPlanner.Plan(model, actual).IsEmpty);
    }

    [Fact]
    public void Index_with_same_name_or_same_columns_already_present_is_skipped()
    {
        var model = Snap(s => { s.AddTable("t", "a", "b"); s.AddIndex("t", "ix_new_name", false, "a"); s.AddIndex("t", "ix_same_name", false, "b"); });
        var actual = Snap(s => { s.AddTable("t", "a", "b"); s.AddIndex("t", "idx_legacy", false, "a"); s.AddIndex("t", "ix_same_name", false, "b"); });
        Assert.Empty(SchemaPlanner.Plan(model, actual).IndexesToCreate);
    }

    [Fact]
    public void Unique_index_is_still_created_when_only_a_non_unique_one_covers_the_columns()
    {
        var model = Snap(s => { s.AddTable("service_payments", "work_order_id"); s.AddIndex("service_payments", "ux_sp_wo", true, "work_order_id"); });
        var actual = Snap(s => { s.AddTable("service_payments", "work_order_id"); s.AddIndex("service_payments", "idx_service_payments_work_order", false, "work_order_id"); });
        var plan = SchemaPlanner.Plan(model, actual);
        Assert.Equal("ux_sp_wo", Assert.Single(plan.IndexesToCreate).Name);
    }

    [Fact]
    public void Existing_unique_index_satisfies_a_non_unique_request()
    {
        var model = Snap(s => { s.AddTable("t", "a"); s.AddIndex("t", "ix_a", false, "a"); });
        var actual = Snap(s => { s.AddTable("t", "a"); s.AddIndex("t", "ux_a", true, "a"); });
        Assert.Empty(SchemaPlanner.Plan(model, actual).IndexesToCreate);
    }

    [Fact]
    public void Planning_is_idempotent_once_the_plan_is_applied()
    {
        var model = Snap(s => { s.AddTable("a", "id", "x"); s.AddTable("b", "id"); s.AddIndex("b", "ux_b", true, "id"); });
        var actual = Snap(s => s.AddTable("a", "id"));
        var plan = SchemaPlanner.Plan(model, actual);
        Assert.False(plan.IsEmpty);
        // apply
        actual.AddTable("b", "id"); actual.AddColumn("a", "x"); actual.AddIndex("b", "ux_b", true, "id");
        Assert.True(SchemaPlanner.Plan(model, actual).IsEmpty);
    }

    [Fact]
    public async Task Reader_abstraction_feeds_the_planner()
    {
        ISchemaReader reader = new FakeReader(Snap(s => s.AddTable("users", "id")));
        var plan = SchemaPlanner.Plan(Snap(s => { s.AddTable("users", "id", "v"); }), await reader.ReadAsync(default));
        Assert.Single(plan.ColumnsToAdd);
    }

    private sealed class FakeReader(SchemaSnapshot snap) : ISchemaReader
    {
        public Task<SchemaSnapshot> ReadAsync(CancellationToken ct) => Task.FromResult(snap);
    }
}
