namespace FrontendSchemeRegistration.UI.UnitTests.Mappers;

using Application.Constants;
using Application.DTOs.Prns;
using AutoMapper;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Constants;
using Moq;
using UI.Mappers;
using UI.ViewModels.Prns;

public class PrnModelMapperTests
{
    private IMapper _mapper;

    [SetUp]
    public void Setup()
    {
        var configuration = new MapperConfiguration(cfg =>
        {
            cfg.AddProfile(new PrnModelMapper());
            cfg.ConstructServicesUsing(type =>
            {
                if (type == typeof(PrnAvailableAcceptanceYearsResolver))
                {
                    var mock = new Mock<IValueResolver<PrnModel, object, int[]>>();
                    mock.Setup(x => x.Resolve(
                            It.IsAny<PrnModel>(),
                            It.IsAny<BasePrnViewModel>(),
                            It.IsAny<int[]>(),
                            It.IsAny<ResolutionContext>()))
                        .Returns([2025]);

                    return mock.Object;
                }

                if (type == typeof(PrnDecemberWasteFlashWindowResolver))
                {
                    var mock = new Mock<IValueResolver<PrnModel, object, bool>>();
                    mock.Setup(x => x.Resolve(
                            It.IsAny<PrnModel>(),
                            It.IsAny<object>(),
                            It.IsAny<bool>(),
                            It.IsAny<ResolutionContext>()))
                        .Returns(false);

                    return mock.Object;
                }

                return null!;
            });
        });

        _mapper = configuration.CreateMapper();
    }

    [Test]
    public void Map_PrnModel_To_BasePrnViewModel_Maps_All_Properties()
    {
        // Arrange
        var issueDate = new DateTime(2025, 5, 15, 0, 0, 0, DateTimeKind.Utc);
        var prnModel = new PrnModel
        {
            ExternalId = Guid.NewGuid(),
            PrnNumber = "PRN12345",
            MaterialName = "Paper or board",
            IssueDate = issueDate,
            DecemberWaste = true,
            IssuedByOrg = "Test Org",
            TonnageValue = 100,
            PrnStatus = "AWAITINGACCEPTANCE",
            ObligationYear = "2026",
            IssuerNotes = "Test notes",
            IsExport = false
        };

        // Act
        var result = _mapper.Map<BasePrnViewModel>(prnModel);

        // Assert
        result.ExternalId.Should().Be(prnModel.ExternalId);
        result.PrnOrPernNumber.Should().Be("PRN12345");
        result.Material.Should().Be("Paper or board");
        result.DateIssued.Should().Be(issueDate);
        result.IsDecemberWaste.Should().BeTrue();
        result.IssuedBy.Should().Be("Test Org");
        result.Tonnage.Should().Be(100);
        result.ApprovalStatus.Should().Be(PrnStatus.AwaitingAcceptance);
        result.ObligationYear.Should().Be(2026);
        result.AdditionalNotes.Should().Be("Test notes");
        result.NoteType.Should().Be(PrnConstants.PrnText);
        result.IsStatusEditable.Should().BeTrue();
        result.IsInDecemberWasteFlashWindow.Should().BeFalse();
    }

    [Test]
    public void Map_PrnModel_To_BasePrnViewModel_Maps_IsExport_To_Pern()
    {
        // Arrange
        var prnModel = new PrnModel
        {
            IsExport = true
        };

        // Act
        var result = _mapper.Map<BasePrnViewModel>(prnModel);

        // Assert
        result.NoteType.Should().Be(PrnConstants.PernText);
    }

    [TestCase("2026", 2026)]
    [TestCase("2025", 2025)]
    [TestCase("invalid", 0)]
    [TestCase("", 0)]
    [TestCase(null, 0)]
    public void Map_PrnModel_To_BasePrnViewModel_Parses_ObligationYear(string obligationYear, int expected)
    {
        // Arrange
        var prnModel = new PrnModel
        {
            ExternalId = Guid.NewGuid(),
            PrnNumber = "PRN001",
            MaterialName = "Glass",
            IssueDate = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            DecemberWaste = false,
            IssuedByOrg = "Test Org",
            TonnageValue = 25,
            PrnStatus = "ACCEPTED",
            ObligationYear = obligationYear,
            IsExport = false
        };

        // Act
        var result = _mapper.Map<BasePrnViewModel>(prnModel);

        // Assert
        result.ObligationYear.Should().Be(expected);
    }

    [TestCase("AWAITINGACCEPTANCE", PrnStatus.AwaitingAcceptance)]
    [TestCase("CANCELED", PrnStatus.Cancelled)]
    [TestCase("ACCEPTED", "ACCEPTED")]
    [TestCase("REJECTED", "REJECTED")]
    public void Map_PrnModel_To_BasePrnViewModel_Maps_Status_Correctly(string prnStatus, string expectedStatus)
    {
        // Arrange
        var prnModel = new PrnModel
        {
            ExternalId = Guid.NewGuid(),
            PrnNumber = "PRN002",
            MaterialName = "Plastic",
            IssueDate = new DateTime(2025, 2, 20, 0, 0, 0, DateTimeKind.Utc),
            DecemberWaste = false,
            IssuedByOrg = "Test Org",
            TonnageValue = 75,
            PrnStatus = prnStatus,
            ObligationYear = "2025",
            IsExport = false
        };

        // Act
        var result = _mapper.Map<BasePrnViewModel>(prnModel);

        // Assert
        result.ApprovalStatus.Should().Be(expectedStatus);
    }

    [Test]
    public void Map_PrnModel_To_PrnSearchResultViewModel_Maps_Base_Properties()
    {
        // Arrange
        var prnModel = new PrnModel
        {
            ExternalId = Guid.NewGuid(),
            PrnNumber = "PRN33333",
            MaterialName = "Aluminium",
            IssueDate = new DateTime(2025, 4, 20, 0, 0, 0, DateTimeKind.Utc),
            DecemberWaste = true,
            IssuedByOrg = "Search Test Org",
            TonnageValue = 120,
            PrnStatus = "REJECTED",
            ObligationYear = "2025",
            IsExport = false,
            IssuerNotes = "Search test notes"
        };

        // Act
        var result = _mapper.Map<PrnSearchResultViewModel>(prnModel);

        // Assert
        result.ExternalId.Should().Be(prnModel.ExternalId);
        result.PrnOrPernNumber.Should().Be("PRN33333");
        result.Material.Should().Be("Aluminium");
        result.DateIssued.Should().Be(new DateTime(2025, 4, 20, 0, 0, 0, DateTimeKind.Utc));
        result.IsDecemberWaste.Should().BeTrue();
        result.IssuedBy.Should().Be("Search Test Org");
        result.Tonnage.Should().Be(120);
        result.ApprovalStatus.Should().Be("REJECTED");
        result.ObligationYear.Should().Be(2025);
        result.AdditionalNotes.Should().Be("Search test notes");
    }
}
